
using System.Collections.Generic;
using Godot;

namespace Jogo;

/// <summary>
/// Atalho em círculo: abre onde o cursor está enquanto o botão direito fica apertado. Soltar em cima de uma fatia pega a
/// ordem dela; soltar no meio, ou fora da roda, não faz nada.
/// </summary>
public partial class MenuRadial : Control
{
    private const float Dentro = 62f, Fora = 142f, Vao = 0.022f, LadoDoIcone = 46f, Margem = 14f;

    private sealed record Fatia(string Ordem, string Icone, string Nome);

    // Em sentido horário, a partir do alto.
    private static readonly Fatia[] Fatias =
    [
        new("forma:base:duplo", "forma_duplo", "Construir"),
        new("buraco", "buraco", "Cavar"),
        new("tunel:3", "tunel", "Túnel"),
        new("cortar", "cortar", "Cortar"),
        new("colher", "colher", "Colher"),
        new("plantar", "plantar", "Plantar"),
        new("posto:base:deposito", "posto_armazem", "Guardar"),
        new("cavar", "cavar", "Minerar"),
        new("limpar", "limpar", "Limpar"),
        new("reparar", "reparar", "Reparar"),
        new("aplainar", "aplainar", "Aplainar"),
        new("urgente", "urgente", "Urgente"),
    ];

    // Com Gelmos escolhidos, a roda é deles. Ícone "vetor:" é desenhado aqui mesmo.
    private static readonly Fatia[] DoGelmo =
    [
        new("gelmo:ir", "vetor:ir", "Ir até aqui"),
        new("gelmo:entrar", "vetor:entrar", "Entrar na tarefa"),
        new("gelmo:atacar", "espada", "Atacar"),
        new("gelmo:avancar", "vetor:avancar", "Mover atacando"),
        new("gelmo:agressivo", "vetor:agressivo", "Agressivo"),
        new("gelmo:defensivo", "escudo", "Defensivo"),
        new("gelmo:naoatirar", "vetor:naoatirar", "Não atirar"),
        new("gelmo:pegar", "vetor:pegar", "Pegar"),
        new("gelmo:soltar", "vetor:soltar", "Largar aqui"),
        new("gelmo:trabalhar", "martelo", "Trabalhar"),
        new("gelmo:tirar", "capacete", "Tirar arma"),
        new("gelmo:parar", "vetor:parar", "Ficar parado"),
    ];

    private Fatia[] _fatias = Fatias;
    // O que não serve no lugar apontado fica apagado, com o motivo no meio; e o que muda de nome conforme o lugar.
    private IReadOnlyDictionary<string, string> _semUso = new Dictionary<string, string>(), _nomes = new Dictionary<string, string>();

    private Vector2 _meio;
    private int _sob = -1;

    public bool Aberto => Visible;

    public override void _Ready()
    {
        (MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public void Abrir(Vector2 cursor, bool aosGelmos, IReadOnlyDictionary<string, string>? semUso = null, IReadOnlyDictionary<string, string>? nomes = null)
    {
        (_semUso, _nomes) = (semUso ?? new Dictionary<string, string>(), nomes ?? new Dictionary<string, string>());
        _fatias = aosGelmos ? DoGelmo : Fatias;
        // Perto da borda, a roda entra na tela.
        var borda = Vector2.One * (Fora + Margem);
        _meio = cursor.Clamp(borda, Size - borda);
        _sob = -1;
        Visible = true;
        Apontar(cursor);
        QueueRedraw();
    }

    public void Apontar(Vector2 cursor)
    {
        var ate = cursor - _meio;
        var sob = ate.Length() < Dentro || ate.Length() > Fora + 60f ? -1 : Mathf.PosMod(Mathf.RoundToInt((ate.Angle() + Mathf.Pi / 2f) / Mathf.Tau * _fatias.Length), _fatias.Length);
        if (sob == _sob) return;
        _sob = sob;
        QueueRedraw();
    }

    /// <summary>Fecha e devolve a ordem apontada, ou nulo.</summary>
    public string? Fechar()
    {
        Visible = false;
        return _sob < 0 || _semUso.ContainsKey(_fatias[_sob].Ordem) ? null : _fatias[_sob].Ordem;
    }

    public override void _Draw()
    {
        var passo = Mathf.Tau / _fatias.Length;
        for (var i = 0; i < _fatias.Length; i++)
        {
            var centro = -Mathf.Pi / 2f + i * passo;
            var ligado = i == _sob;
            var fatia = Contorno(centro - passo / 2f, centro + passo / 2f, ligado ? 6f : 0f);
            DrawColoredPolygon(fatia, ligado ? new Color(0.36f, 0.26f, 0.17f, 0.95f) : Estilo.Fundo);
            DrawPolyline([.. fatia, fatia[0]], ligado ? Estilo.Laranja : Estilo.Traco with { A = 0.75f }, ligado ? 2f : 1.2f, true);
            var lado = ligado ? LadoDoIcone + 6f : LadoDoIcone;
            var onde = _meio + Vector2.FromAngle(centro) * ((Dentro + Fora) / 2f + (ligado ? 3f : 0f));
            if (_fatias[i].Icone.StartsWith("vetor:")) Desenhar(_fatias[i].Icone[6..], onde, lado);
            else if (Estilo.Icone(_fatias[i].Icone) is { } icone) DrawTextureRect(icone, new Rect2(onde - Vector2.One * lado / 2f, Vector2.One * lado), false);
            if (_semUso.ContainsKey(_fatias[i].Ordem)) DrawColoredPolygon(fatia, Estilo.Fundo with { A = 0.66f });
        }
        DrawCircle(_meio, Dentro - 6f, Estilo.Fundo);
        DrawArc(_meio, Dentro - 6f, 0, Mathf.Tau, 48, Estilo.Traco with { A = 0.75f }, 1.2f, true);
        var letra = Estilo.Tema.DefaultFont ?? ThemeDB.FallbackFont;
        var (texto, cor) = ("Fechar", Estilo.Fraca);
        if (_sob >= 0)
        {
            var ordem = _fatias[_sob].Ordem;
            (texto, cor) = _semUso.TryGetValue(ordem, out var motivo) ? (motivo, Estilo.Fraca) : (_nomes.GetValueOrDefault(ordem, _fatias[_sob].Nome), Estilo.Tinta);
        }
        var largura = Dentro * 2f - 20f;
        var alto = letra.GetMultilineStringSize(texto, HorizontalAlignment.Center, largura, 16).Y;
        DrawMultilineString(letra, _meio + new Vector2(-largura / 2f, letra.GetAscent(16) - alto / 2f), texto, HorizontalAlignment.Center, largura, 16, -1, cor);
    }

    private void Desenhar(string qual, Vector2 meio, float lado)
    {
        var r = lado * 0.42f;
        if (qual == "parar")
        {
            var vermelho = new Color("e5575c");
            DrawArc(meio, r, 0, Mathf.Tau, 40, vermelho, r * 0.24f, true);
            DrawLine(meio + new Vector2(-r, -r) * 0.68f, meio + new Vector2(r, r) * 0.68f, vermelho, r * 0.24f, true);
            return;
        }
        var seta = new Color("6fb7ff");
        var brava = new Color("ff8a3d");
        if (qual == "avancar")
        {
            // A seta de ir, com um corte na frente.
            DrawColoredPolygon([meio + new Vector2(-r, -r * 0.2f), meio + new Vector2(-r * 0.15f, -r * 0.2f), meio + new Vector2(-r * 0.15f, -r * 0.56f),
                meio + new Vector2(r * 0.6f, 0), meio + new Vector2(-r * 0.15f, r * 0.56f), meio + new Vector2(-r * 0.15f, r * 0.2f), meio + new Vector2(-r, r * 0.2f)], seta);
            DrawLine(meio + new Vector2(r * 0.25f, r), meio + new Vector2(r, -r), brava, r * 0.2f, true);
            return;
        }
        if (qual == "agressivo")
        {
            // Duas setas saindo: vai atrás.
            for (var i = 0; i < 2; i++)
            {
                var x = -r * 0.75f + i * r * 0.75f;
                DrawPolyline([meio + new Vector2(x, -r * 0.7f), meio + new Vector2(x + r * 0.65f, 0), meio + new Vector2(x, r * 0.7f)], brava, r * 0.26f, true);
            }
            return;
        }
        if (qual == "naoatirar")
        {
            // Uma flecha riscada.
            DrawLine(meio + new Vector2(-r, 0), meio + new Vector2(r * 0.55f, 0), Estilo.Tinta, r * 0.18f, true);
            DrawColoredPolygon([meio + new Vector2(r, 0), meio + new Vector2(r * 0.4f, -r * 0.36f), meio + new Vector2(r * 0.4f, r * 0.36f)], Estilo.Tinta);
            DrawLine(meio + new Vector2(-r * 0.68f, -r * 0.68f), meio + new Vector2(r * 0.68f, r * 0.68f), new Color("e5575c"), r * 0.24f, true);
            return;
        }
        var caixa = Estilo.Moldura(new Color("b98a52"), new Color("6a4a2a"), 2);
        if (qual == "ir")
        {
            // Uma seta até uma marca no chão.
            DrawColoredPolygon([meio + new Vector2(-r, -r * 0.22f), meio + new Vector2(r * 0.1f, -r * 0.22f), meio + new Vector2(r * 0.1f, -r * 0.6f),
                meio + new Vector2(r * 0.9f, 0), meio + new Vector2(r * 0.1f, r * 0.6f), meio + new Vector2(r * 0.1f, r * 0.22f), meio + new Vector2(-r, r * 0.22f)], seta);
            DrawLine(meio + new Vector2(-r, r * 0.9f), meio + new Vector2(r, r * 0.9f), Estilo.Tinta, r * 0.16f, true);
            return;
        }
        if (qual == "entrar")
        {
            // A bandeira da obra, com um mais.
            DrawLine(meio + new Vector2(-r * 0.7f, -r), meio + new Vector2(-r * 0.7f, r), Estilo.Tinta, r * 0.18f, true);
            DrawColoredPolygon([meio + new Vector2(-r * 0.6f, -r), meio + new Vector2(r * 0.5f, -r * 0.6f), meio + new Vector2(-r * 0.6f, -r * 0.15f)], new Color("ffc21f"));
            DrawLine(meio + new Vector2(r * 0.1f, r * 0.55f), meio + new Vector2(r, r * 0.55f), seta, r * 0.22f, true);
            DrawLine(meio + new Vector2(r * 0.55f, r * 0.1f), meio + new Vector2(r * 0.55f, r), seta, r * 0.22f, true);
            return;
        }
        if (qual == "pegar")
        {
            DrawColoredPolygon([meio + new Vector2(0, -r), meio + new Vector2(r * 0.56f, -r * 0.46f), meio + new Vector2(r * 0.22f, -r * 0.46f),
                meio + new Vector2(r * 0.22f, r * 0.08f), meio + new Vector2(-r * 0.22f, r * 0.08f), meio + new Vector2(-r * 0.22f, -r * 0.46f), meio + new Vector2(-r * 0.56f, -r * 0.46f)], seta);
            DrawStyleBox(caixa, new Rect2(meio + new Vector2(-r * 0.7f, r * 0.2f), new Vector2(r * 1.4f, r * 0.86f)));
            return;
        }
        // Largar: uma seta para baixo, e o item no chão.
        DrawColoredPolygon([meio + new Vector2(-r * 0.22f, -r), meio + new Vector2(r * 0.22f, -r), meio + new Vector2(r * 0.22f, -r * 0.3f),
            meio + new Vector2(r * 0.56f, -r * 0.3f), meio + new Vector2(0, r * 0.26f), meio + new Vector2(-r * 0.56f, -r * 0.3f), meio + new Vector2(-r * 0.22f, -r * 0.3f)], seta);
        DrawStyleBox(caixa, new Rect2(meio + new Vector2(-r * 0.7f, r * 0.34f), new Vector2(r * 1.4f, r * 0.86f)));
    }

    private Vector2[] Contorno(float de, float ate, float cresce)
    {
        const int Partes = 10;
        var pontos = new Vector2[Partes * 2 + 2];
        for (var i = 0; i <= Partes; i++)
        {
            // O vão entre as fatias tem a mesma largura dentro e fora.
            float fora = Fora + cresce, folgaFora = Vao, folgaDentro = Vao * Fora / Dentro;
            pontos[i] = _meio + Vector2.FromAngle(Mathf.Lerp(de + folgaFora, ate - folgaFora, i / (float)Partes)) * fora;
            pontos[^(i + 1)] = _meio + Vector2.FromAngle(Mathf.Lerp(de + folgaDentro, ate - folgaDentro, i / (float)Partes)) * Dentro;
        }
        return pontos;
    }
}
