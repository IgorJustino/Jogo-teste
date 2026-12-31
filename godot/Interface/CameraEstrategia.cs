using Godot;
using Simulacao.Terreno;
using Simulacao.Salvamento;

namespace Jogo;

/// <summary>
/// Câmera de jogo de estratégia: gira em torno de um ponto no chão, o "foco".
/// WASD/setas movem, Q/E ou botão do meio giram, a roda aproxima e Shift acelera.
/// </summary>
public partial class CameraEstrategia : Camera3D
{
    private const float VelocidadeDeGiro = 1.8f;
    private const float SensibilidadeDoMouse = 0.005f;

    private Mundo? _mundo;
    private Vector3 _foco;
    private float _giro = Mathf.Pi / 4f;
    private float _inclinacao = 0.45f;
    // Lente de 50° na vertical: mais fechada que o padrão de 75°, achata menos os blocos de perto.
    private const float Lente = 50f;
    private float _distancia = 30f;
    private float _distanciaDesejada = 30f;

    public void Iniciar(Mundo mundo)
    {
        _mundo = mundo;
        Fov = Lente;
        _foco = new Vector3(mundo.Largura / 2f, 0, mundo.Profundidade / 2f);
        _foco.Y = AlturaDoFoco();
        Posicionar();
    }

    public CameraSalva TirarRetrato() => new(_foco.X, _foco.Y, _foco.Z, _giro, _inclinacao, _distancia, _distanciaDesejada);

    public void Restaurar(CameraSalva camera)
    {
        _foco = new Vector3(camera.X, camera.Y, camera.Z);
        (_giro, _inclinacao, _distancia, _distanciaDesejada) = (camera.Giro, camera.Inclinacao, camera.Distancia, camera.DistanciaDesejada);
        Posicionar();
    }

    /// <summary>Leva a câmera até um ponto do mapa.</summary>
    public void Focar(Vector3 ponto)
    {
        (_foco.X, _foco.Z) = (ponto.X, ponto.Z);
        _distanciaDesejada = Mathf.Min(_distanciaDesejada, 30f);
    }

    /// <summary>Volta lenta em torno do foco, atrás do menu inicial.</summary>
    public void Passear(float segundos)
    {
        _giro += segundos * 0.03f;
        Posicionar();
    }

    public override void _UnhandledInput(InputEvent evento)
    {
        switch (evento)
        {
            case InputEventMouseButton { Pressed: true, CtrlPressed: false, ButtonIndex: MouseButton.WheelUp }:
                Aproximar(0.88f);
                break;
            case InputEventMouseButton { Pressed: true, CtrlPressed: false, ButtonIndex: MouseButton.WheelDown }:
                Aproximar(1.14f);
                break;
            case InputEventMouseMotion movimento when (movimento.ButtonMask & MouseButtonMask.Middle) != 0:
                _giro -= movimento.Relative.X * SensibilidadeDoMouse;
                _inclinacao = Mathf.Clamp(_inclinacao + movimento.Relative.Y * SensibilidadeDoMouse, 0.25f, 1.5f);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (_mundo is null) return;
        // Tempo de verdade: a câmera anda igual com o jogo pausado ou acelerado.
        var dt = (float)Relogio.Real;

        _giro += Eixo(Key.Q, Key.E) * VelocidadeDeGiro * dt;

        var direcao = new Vector3(
            Mathf.Clamp(Eixo(Key.A, Key.D) + Eixo(Key.Left, Key.Right), -1f, 1f), 0,
            Mathf.Clamp(Eixo(Key.W, Key.S) + Eixo(Key.Up, Key.Down), -1f, 1f));
        // Quanto mais longe a câmera, mais rápido ela anda.
        var velocidade = _distancia * (Input.IsKeyPressed(Key.Shift) ? 1.6f : 0.7f);
        _foco += direcao.LimitLength().Rotated(Vector3.Up, _giro) * velocidade * dt;
        _foco.X = Mathf.Clamp(_foco.X, 0, _mundo.Largura - 1);
        _foco.Z = Mathf.Clamp(_foco.Z, 0, _mundo.Profundidade - 1);

        // Suavização que não depende da taxa de quadros.
        _foco.Y = Mathf.Lerp(_foco.Y, AlturaDoFoco(), 1f - Mathf.Exp(-6f * dt));
        _distancia = Mathf.Lerp(_distancia, _distanciaDesejada, 1f - Mathf.Exp(-12f * dt));
        Posicionar();
    }

    private void Aproximar(float fator) => _distanciaDesejada = Mathf.Clamp(_distanciaDesejada * fator, 8f, 220f);

    private float AlturaDoFoco() => Mathf.Min(_mundo!.AlturaDoChao((int)_foco.X, (int)_foco.Z), Corte.Altura);

    private void Posicionar()
    {
        var recuo = new Vector3(0, Mathf.Sin(_inclinacao), Mathf.Cos(_inclinacao)) * _distancia;
        Position = _foco + recuo.Rotated(Vector3.Up, _giro);
        // Rotação direta em vez de LookAt, que falha quando se olha quase reto para baixo.
        Rotation = new Vector3(-_inclinacao, _giro, 0);
    }

    // Tecla física: a posição no teclado vale mesmo em leiautes diferentes do QWERTY.
    // Quem está escrevendo um nome não quer mexer a câmera.
    private float Eixo(Key negativa, Key positiva) => GetViewport().GuiGetFocusOwner() is LineEdit ? 0f :
        (Input.IsPhysicalKeyPressed(positiva) ? 1f : 0f) - (Input.IsPhysicalKeyPressed(negativa) ? 1f : 0f);
}
