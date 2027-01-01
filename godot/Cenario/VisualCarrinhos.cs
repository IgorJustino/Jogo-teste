using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>Os carrinhos no trilho e as peças das estações: o guindaste da carga e a esteira da descarga. O carrinho.glb é gerado por ferramentas/trilho.py.</summary>
public partial class VisualCarrinhos : Node3D
{
    // Repetem ferramentas/trilho.py: do meio até cada eixo, altura do eixo, raio da roda e quanto o monte desce na caixa vazia.
    private const float Eixo = 7.6f / 32f, AlturaDoEixo = 8.6f / 32f, Raio = 3.6f / 32f, Fundura = 0.36f;
    private const float AltoDoPoste = 2.2f, AlcanceDoBraco = 1.5f, TrocaPeloLeve = 34f, SomeEm = 190f;

    private static readonly StandardMaterial3D Tinta = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f, MetallicSpecular = 0.1f };
    private static readonly Dictionary<string, Mesh> Malhas = Vestir();
    private static readonly string[] Cargas = ["pedra", "ferro", "cobre", "estanho"];
    // O estanho é o monte de pedra, mais claro e azulado.
    private static readonly StandardMaterial3D TintaDoEstanho = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.6f, AlbedoColor = new Color(1.5f, 1.58f, 1.85f) };

    private Colonia _colonia = null!;
    private readonly Dictionary<Posto, Carro> _carros = [];
    private readonly Dictionary<Posto, Estacao> _estacoes = [];
    private float _tempo;

    private sealed record Carro(Node3D Raiz, Node3D[] Rodas, Node3D[] Montes, Label3D Texto)
    {
        public float Cheio { get; set; }
    }

    private sealed record Estacao(Node3D Raiz, Node3D? Braco, Node3D? Cacamba, Node3D? Esteira)
    {
        public Celula? Parada { get; set; }
    }

    private static Dictionary<string, Mesh> Vestir()
    {
        var malhas = ModelosArmazem.Abrir("carrinho").Malhas;
        foreach (var malha in malhas.Values)
            for (var i = 0; i < malha.GetSurfaceCount(); i++) malha.SurfaceSetMaterial(i, Tinta);
        return malhas;
    }

    /// <summary>O que a estação terá em cima do estrado, para a silhueta da obra.</summary>
    public static Node3D EmObra(bool descarga)
    {
        var raiz = new Node3D();
        Peca("poste", raiz);
        if (descarga) Peca("esteira", raiz);
        else
        {
            Peca("braco", raiz, Vector3.Up * AltoDoPoste);
            Peca("cacamba", raiz);
        }
        return raiz;
    }

    /// <summary>A peça de perto e a de longe, que se trocam pela distância da câmera.</summary>
    private static Node3D Peca(string nome, Node pai, Vector3 onde = default, Material? tinta = null)
    {
        var no = new Node3D { Position = onde };
        for (var detalhe = 0; detalhe < 2; detalhe++)
            no.AddChild(new MeshInstance3D
            {
                Mesh = Malhas[nome + detalhe], MaterialOverride = tinta, CastShadow = detalhe == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeBegin = detalhe == 0 ? 0f : TrocaPeloLeve, VisibilityRangeEnd = detalhe == 0 ? TrocaPeloLeve : SomeEm,
            });
        pai.AddChild(no);
        return no;
    }

    public void Iniciar(Colonia colonia) => _colonia = colonia;

    /// <summary>Mistura vai de 0 (tick anterior) a 1 (tick atual), como nos Gelmos.</summary>
    public void Atualizar(float mistura, float delta)
    {
        _tempo += delta;
        Conferir();
        foreach (var (posto, carro) in _carros) Mover(posto, posto.Carrinho!, carro, mistura, delta);
        foreach (var (posto, estacao) in _estacoes) Virar(posto, estacao);
    }

    private void Conferir()
    {
        foreach (var posto in _carros.Keys.Where(p => p.Carrinho is null).ToArray())
        {
            _carros[posto].Raiz.QueueFree();
            _carros.Remove(posto);
        }
        foreach (var posto in _estacoes.Keys.Where(p => !_colonia.Postos.Contains(p)).ToArray())
        {
            _estacoes[posto].Raiz.QueueFree();
            _estacoes.Remove(posto);
        }
        foreach (var posto in _colonia.Postos)
        {
            if (!posto.Pronto || (posto.Tipo.Carrinho == 0 && !posto.Tipo.Descarga)) continue;
            if (!_estacoes.ContainsKey(posto)) _estacoes.Add(posto, Montar(posto));
            if (posto.Carrinho is null || _carros.ContainsKey(posto)) continue;
            var raiz = new Node3D();
            AddChild(raiz);
            Peca("caixa", raiz);
            var texto = VisualColonia.CriarTexto(new Vector3(0, 1.6f, 0));
            texto.Modulate = VisualColonia.CorDoProblema;
            AddChild(texto);
            raiz.TreeExiting += texto.QueueFree;
            _carros.Add(posto, new Carro(raiz, [Peca("rodas", raiz, new Vector3(-Eixo, AlturaDoEixo, 0)), Peca("rodas", raiz, new Vector3(Eixo, AlturaDoEixo, 0))],
                [.. Cargas.Select(c => c == "estanho" ? Peca("carga_pedra", raiz, tinta: TintaDoEstanho) : Peca("carga_" + c, raiz))], texto));
        }
    }

    private Estacao Montar(Posto posto)
    {
        var raiz = new Node3D { Position = new Vector3(posto.Canto.X + posto.Largura / 2f, posto.Canto.Y, posto.Canto.Z + posto.Profundidade / 2f) };
        AddChild(raiz);
        Peca("poste", raiz);
        if (posto.Tipo.Descarga) return new Estacao(raiz, null, null, Peca("esteira", raiz));
        return new Estacao(raiz, Peca("braco", raiz, Vector3.Up * AltoDoPoste), Peca("cacamba", raiz), null);
    }

    private void Mover(Posto posto, Carrinho carrinho, Carro carro, float mistura, float delta)
    {
        var aviso = _colonia.AvisoDoCarrinho(posto, false);
        if (carro.Texto.Text != aviso) carro.Texto.Text = aviso;
        carro.Raiz.Visible = carrinho.NoTrilho && !Corte.Esconde(carro.Raiz.Position.Y);
        if (!carrinho.NoTrilho)
        {
            carro.Texto.Position = new Vector3(posto.Canto.X + posto.Largura / 2f, posto.Canto.Y + 2.9f, posto.Canto.Z + posto.Profundidade / 2f);
            return;
        }
        var andado = Mathf.Lerp(carrinho.AndadoAntes, carrinho.Andado, mistura);
        // Cada par de rodas pisa no seu ponto do trilho: a caixa vira e se inclina entre os dois.
        var (atras, frente) = (VisualColonia.ParaGodot(carrinho.Ponto(andado - Eixo)), VisualColonia.ParaGodot(carrinho.Ponto(andado + Eixo)));
        var x = (frente - atras).Normalized();
        var z = x.Cross(Vector3.Up).Normalized();
        carro.Raiz.Transform = new Transform3D(new Basis(x, z.Cross(x), z), (atras + frente) / 2f);
        carro.Texto.Position = carro.Raiz.Position + Vector3.Up * 1.7f;
        foreach (var roda in carro.Rodas) roda.Rotation = new Vector3(0, 0, -andado / Raio);

        carro.Cheio = Mathf.Lerp(carro.Cheio, carrinho.Total / (float)posto.Tipo.Carrinho, 1f - Mathf.Exp(-6f * delta));
        // Mostra o que há em maior quantidade.
        var maior = carrinho.Carga.Count == 0 ? null : carrinho.Carga.MaxBy(c => c.Value).Key;
        for (var i = 0; i < Cargas.Length; i++)
        {
            var visivel = maior is null ? carro.Montes[i].Visible && carro.Cheio > 0.01f : i == Math.Max(0, Array.FindIndex(Cargas, maior.EndsWith));
            carro.Montes[i].Visible = visivel;
            if (visivel) carro.Montes[i].Position = Vector3.Down * (Fundura * (1f - carro.Cheio));
        }
    }

    /// <summary>Aponta o braço ou a esteira para onde o carrinho para.</summary>
    private void Virar(Posto posto, Estacao estacao)
    {
        var trabalhando = estacao.Cacamba is not null && posto.Carrinho is { Etapa: EtapaDoCarrinho.Carregando, Total: > 0, NoTrilho: true };
        var parada = _colonia.ParadaDe(posto);
        if (parada is { } c && parada != estacao.Parada)
        {
            estacao.Parada = parada;
            var (meio, alvo) = (estacao.Raiz.Position, VisualColonia.ParaGodot(c.Centro));
            var deLado = c.X < posto.Canto.X || c.X >= posto.Canto.X + posto.Largura;
            var rumo = deLado ? new Vector3(Mathf.Sign(alvo.X - meio.X), 0, 0) : new Vector3(0, 0, Mathf.Sign(alvo.Z - meio.Z));
            var giro = new Vector3(0, Mathf.Atan2(-rumo.Z, rumo.X), 0);
            var falta = new Vector3(alvo.X - meio.X, 0, alvo.Z - meio.Z);
            if (estacao.Braco is { } braco)
            {
                // O braço gira até o meio do carrinho, onde quer que ele pare ao longo da estação.
                braco.Rotation = new Vector3(0, Mathf.Atan2(-falta.Z, falta.X), 0);
                braco.Scale = new Vector3(falta.Length() / AlcanceDoBraco, 1, 1);
                (estacao.Cacamba!.Position, estacao.Cacamba.Rotation) = (falta + Vector3.Up * AltoDoPoste, braco.Rotation);
            }
            if (estacao.Esteira is { } esteira)
                (esteira.Rotation, esteira.Position) = (giro, falta - rumo * AlcanceDoBraco + Vector3.Up * (alvo.Y - meio.Y));
        }
        if (estacao.Cacamba is { } balde)
        {
            // Desce até o carrinho e sobe enquanto carrega.
            var desce = trabalhando && posto.Carrinho!.Total < posto.Tipo.Carrinho ? 0.16f - 0.16f * Mathf.Cos(_tempo * 5f) : 0f;
            balde.Position = balde.Position with { Y = Mathf.MoveToward(balde.Position.Y, AltoDoPoste - desce, 0.03f) };
        }
    }
}
