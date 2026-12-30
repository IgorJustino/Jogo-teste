using System;
using System.Collections.Generic;
using Godot;
using Simulacao.Colonia;

namespace Jogo;

/// <summary>
/// As peças móveis da bancada. A manivela segue a animação do Gelmo; na corda, as duas rodas e a correia andam com ela;
/// no tecido, a alavanca engata o rolo e as rodas param. Ao parar, cada peça fica onde está.
/// </summary>
public partial class VisualBancada : Node3D
{
    private const string Corda = "base:corda", Tecido = "base:tecido";
    // As mesmas medidas de ferramentas/corda.py, em unidades do arquivo.
    private const float Grande = 0.74f, Pequena = 0.38f, Solta = 0.3f, Inclina = 24f * Mathf.Pi / 180f, FolhasCheias = 45f, PassoDaCostura = 0.17f;

    private static readonly StandardMaterial3D FantasmaDaCorda = Fantasma("d2ab66"), FantasmaDoTecido = Fantasma("6d6236");
    private static readonly StandardMaterial3D Linha = new() { AlbedoColor = new Color("e9cf98"), Roughness = 0.9f };
    private static readonly Dictionary<string, Vector3> Lugares = [];
    private static readonly (Vector3[] Pontos, float[] Somas) Correia = TracarCorreia();
    private static readonly int Pontos = ContarPontos();

    private readonly Node3D _manivela, _grande, _pequena, _rolo, _lanterna, _alavanca, _folhas, _corda, _tecido;
    private readonly MeshInstance3D _vultoDaCorda, _vultoDoTecido;
    private readonly MultiMesh _costura;
    private float _fracao, _roda, _voltaDoRolo, _engate, _feito, _fibras;
    private bool _comecou;

    /// <summary>Quem está girando agora; o visual da colônia preenche a cada quadro.</summary>
    public Gelmo? Quem { get; set; }

    /// <summary>Em que ponto da volta a manivela está, de 0 a 1.</summary>
    public float Fracao => _fracao;

    /// <summary>A máquina desenha este item no lugar do modelo comum.</summary>
    public static bool Mostra(string tipo) => tipo is Corda or Tecido or "base:fibra";

    public VisualBancada()
    {
        Transform = ModelosBancada.NoPosto;
        AddChild(Peca("Correia", out _));
        _manivela = Peca("Manivela", out _);
        _grande = Peca("RodaGrande", out _);
        _pequena = Peca("RodaPequena", out _);
        _rolo = Peca("Rolo", out _);
        _lanterna = Peca("Lanterna", out _);
        _alavanca = Peca("Alavanca", out _);
        _folhas = Peca("Folhas", out _);
        _corda = Peca("Corda", out _);
        _tecido = Peca("Tecido", out _);
        foreach (var no in (Node3D[])[_manivela, _grande, _pequena, _rolo, _lanterna, _alavanca, _folhas, _corda, _tecido]) AddChild(no);
        // O vulto não gira: girando, a ordem da transparência mudaria e ele clarearia no meio da volta.
        AddChild(Peca("Corda", out _vultoDaCorda));
        AddChild(Peca("Tecido", out _vultoDoTecido));
        (_vultoDaCorda.MaterialOverride, _vultoDoTecido.MaterialOverride) = (FantasmaDaCorda, FantasmaDoTecido);
        _vultoDaCorda.CastShadow = _vultoDoTecido.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _costura = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new BoxMesh { Size = new Vector3(0.09f, 0.06f, 0.05f), Material = Linha }, InstanceCount = Pontos };
        AddChild(new MultiMeshInstance3D { Multimesh = _costura, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>Fracao: onde a mão do Gelmo está na volta, que é também onde a manivela tem de estar.</summary>
    public void Girar(float fracao, bool tecido)
    {
        var andou = Mathf.PosMod(fracao - _fracao, 1f);
        // Um recuo pequeno é só arredondamento, e não uma volta inteira.
        if (andou > 0.9f) return;
        _fracao = fracao;
        if (tecido) _voltaDoRolo = Mathf.PosMod(_voltaDoRolo + andou, 1f);
        // As duas rodas voltam juntas ao começo: a pequena já deu duas voltas inteiras.
        else _roda = Mathf.PosMod(_roda + andou, 1f);
        PorNoLugar();
    }

    public void Atualizar(Colonia colonia, Posto posto, float delta)
    {
        var tecido = posto.Receita.Sai == Tecido;
        var engate = Mathf.MoveToward(_engate, tecido ? 1f : 0f, _comecou ? delta / 0.35f : 1f);
        if (engate != _engate || !_comecou)
        {
            _engate = engate;
            PorNoLugar();
        }

        var pronto = posto.Saidas.Count > 0 ? colonia.ItemEm(posto.Saidas[0])?.Tipo : null;
        if (pronto is not null) _feito = 0f;
        else if (Quem is not null) _feito = Mathf.Clamp(Quem.Trabalho / posto.Receita.Segundos, 0.001f, 1f);
        Produto(_corda, _vultoDaCorda, pronto == Corda, pronto is null && !tecido, new Vector3(1, 1, 0));
        Produto(_tecido, _vultoDoTecido, pronto == Tecido, pronto is null && tecido, new Vector3(0, 1, 1));

        var ha = 0f;
        foreach (var c in posto.Entradas) ha += colonia.ItemEm(c)?.Quantidade ?? 0;
        if (ha != _fibras || !_comecou)
        {
            // Sobe e desce aos poucos, e não de uma viagem para a outra.
            _fibras = _comecou ? Mathf.MoveToward(_fibras, ha, delta * Mathf.Max(20f, Mathf.Abs(ha - _fibras) * 3f)) : ha;
            var cheia = Mathf.Min(1f, _fibras / FolhasCheias);
            _folhas.Visible = _fibras > 0f;
            _folhas.Position = Lugares["Folhas"] + Vector3.Up * 0.43f * cheia;
            _folhas.Scale = new Vector3(0.86f + 0.14f * cheia, 0.35f + 0.65f * cheia, 0.86f + 0.14f * cheia);
        }
        _comecou = true;
        Quem = null;
    }

    private void Produto(Node3D cheio, MeshInstance3D vulto, bool pronto, bool fazendo, Vector3 cresce)
    {
        fazendo &= _feito > 0f;
        (cheio.Visible, vulto.Visible) = (pronto || fazendo, fazendo);
        if (cheio.Visible) cheio.Scale = (pronto ? 1f : 0.4f + 0.57f * _feito) * cresce + (Vector3.One - cresce);
    }

    private void PorNoLugar()
    {
        _manivela.Rotation = new Vector3(0, 0, -_fracao * Mathf.Tau);
        _grande.Rotation = new Vector3(0, 0, -_roda * Mathf.Tau);
        _pequena.Rotation = _corda.Rotation = new Vector3(0, 0, 2f * _roda * Mathf.Tau);
        _rolo.Rotation = _lanterna.Rotation = _tecido.Rotation = new Vector3(-_voltaDoRolo * Mathf.Tau, 0, 0);
        _lanterna.Position = Lugares["Lanterna"] + Vector3.Left * Solta * (1f - _engate);
        _alavanca.Rotation = new Vector3(0, 0, Inclina * (1f - 2f * _engate));
        var (pontos, somas) = Correia;
        var total = somas[^1];
        var andou = _roda * Mathf.Tau * Grande;
        for (var k = 0; k < Pontos; k++)
        {
            var d = Mathf.PosMod(k * total / Pontos - andou, total);
            var i = Array.BinarySearch(somas, d);
            i = Math.Min(i < 0 ? ~i - 1 : i, pontos.Length - 2);
            var rumo = (pontos[i + 1] - pontos[i]).Normalized();
            var lado = (Vector3.Back - rumo * rumo.Z).Normalized();
            _costura.SetInstanceTransform(k, new Transform3D(new Basis(rumo, lado.Cross(rumo), lado), pontos[i].Lerp(pontos[i + 1], (d - somas[i]) / (somas[i + 1] - somas[i]))));
        }
    }

    private static MeshInstance3D Peca(string nome, out MeshInstance3D peca)
    {
        Lugares[nome] = ModelosBancada.Lugar(nome);
        return peca = new MeshInstance3D { Mesh = ModelosBancada.Peca(nome), Position = Lugares[nome] };
    }

    private static StandardMaterial3D Fantasma(string cor) => new()
    {
        AlbedoColor = new Color(cor) { A = 0.22f },
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        Roughness = 1f,
    };

    /// <summary>O caminho da correia cruzada, na ordem em que ela corre, e a distância de cada ponto até o começo.</summary>
    private static (Vector3[], float[]) TracarCorreia()
    {
        var (g, p) = (ModelosBancada.Lugar("RodaGrande"), ModelosBancada.Lugar("RodaPequena"));
        var linha = p - g;
        var (rumo, abre) = (Mathf.Atan2(linha.Y, linha.X), Mathf.Acos((Grande + Pequena) / linha.Length()));
        var arco = Mathf.Tau - 2f * abre;
        var chega = rumo + Mathf.Tau - abre + Mathf.Pi;
        var pontos = new List<Vector3>();
        for (var i = 0; i < 60; i++) pontos.Add(Em(g, Grande, rumo + abre + arco * i / 59f));
        // Os dois lances se cruzam: um passa na frente do outro.
        Lance(pontos[^1], Em(p, Pequena, chega), 0.05f);
        for (var i = 0; i < 40; i++) pontos.Add(Em(p, Pequena, chega - arco * i / 39f));
        Lance(pontos[^1], pontos[0], -0.05f);
        pontos.Add(pontos[0]);
        var somas = new float[pontos.Count];
        for (var i = 1; i < somas.Length; i++) somas[i] = somas[i - 1] + pontos[i].DistanceTo(pontos[i - 1]);
        return ([.. pontos], somas);

        static Vector3 Em(Vector3 c, float raio, float a) => c + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * raio;

        void Lance(Vector3 de, Vector3 ate, float desvio)
        {
            for (var i = 1; i < 24; i++) pontos.Add(de.Lerp(ate, i / 24f) + Vector3.Back * desvio * Mathf.Sin(Mathf.Pi * i / 24f));
        }
    }

    /// <summary>Uma volta da roda anda um número inteiro de pontos da costura: assim o ciclo fecha sem salto.</summary>
    private static int ContarPontos()
    {
        var (total, volta) = (Correia.Somas[^1], Mathf.Tau * Grande);
        var perto = Mathf.RoundToInt(total / PassoDaCostura);
        var (melhor, menor) = (perto, float.MaxValue);
        for (var n = perto - 12; n <= perto + 12; n++)
        {
            var sobra = Mathf.Abs(volta * n / total - Mathf.Round(volta * n / total));
            if (sobra < menor) (melhor, menor) = (n, sobra);
        }
        return melhor;
    }
}
