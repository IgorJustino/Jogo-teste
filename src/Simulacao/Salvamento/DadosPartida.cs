using System.Numerics;
using System.Text.Json.Serialization;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Simulacao.Salvamento;

// Contrato fechado: o arquivo nunca informa nomes de tipos CLR.
internal readonly record struct LugarSalvo(int X, int Y, int Z)
{
    public static implicit operator LugarSalvo(Celula c) => new(c.X, c.Y, c.Z);
    public static implicit operator Celula(LugarSalvo c) => new(c.X, c.Y, c.Z);
}
internal readonly record struct PontoSalvo(float X, float Y, float Z)
{
    public static implicit operator PontoSalvo(Vector3 p) => new(p.X, p.Y, p.Z);
    public static implicit operator Vector3(PontoSalvo p) => new(p.X, p.Y, p.Z);
}

/// <summary>Dados opcionais da câmera; a simulação apenas os transporta.</summary>
public sealed record CameraSalva(float X, float Y, float Z, float Giro, float Inclinacao, float Distancia, float DistanciaDesejada);

/// <summary>Identificação apresentada na lista de salvamentos. A data vem de quem chama.</summary>
public sealed record CabecalhoSalvo(int Versao, string Nome, DateTimeOffset Data, string[] Mods, int Dia);

internal sealed record MundoSalvo(int Largura, int Altura, int Profundidade, string[] Nomes, int[] Sequencias);
internal sealed record AguaSalva(float Nivel, bool Ativa, byte[] Leito, byte[] Teto, float[] Profundidades,
    float[] ParaX, float[] ParaZ, byte[] PisoMinimo, int[] Nascente, int[] Foz, int X0, int X1);
internal sealed record PlantaSalva(Planta Planta, double? Plantada, int Etapa, float EscalaFinal, float Dano = 0f, double Sara = 0, double? Fase = null, int Visitas = 0);
internal sealed record EnxameSalvo(int Abelhas, int Favos, float Voo, int Visitas, float Mel, int Cria);
internal sealed record ItemSalvo(string Id, string Tipo, int Quantidade, LugarSalvo Celula, string? Carregador, string? VestidoPor, bool Solto, EnxameSalvo? Enxame = null, bool Recolher = false, bool Fica = false);
internal sealed record PedidoSalvo(string Id, string Receita, int Restante, string? Conjunto = null, int Lote = 0);
internal sealed record PonteSalva(string Id, LugarSalvo A, LugarSalvo B, LugarSalvo[] Celulas, int Cordas);
internal sealed record PostoSalvo(string Id, string Tipo, LugarSalvo Canto, bool Pronto, bool Girado, bool Trancada,
    float Dano, bool SemCristal, string? Receita, float Gerado, bool Urgente, PedidoSalvo[] Encomendas, PonteSalva? Ponte, bool SemChao,
    float? Crescido = null, EnxameSalvo? Enxame = null, string? Planta = null, string[]? Lascas = null, int Tiros = 0, LugarSalvo[]? Trecho = null, CarrinhoSalvo? Carrinho = null,
    string? Propria = null, int? Setor = null, string? SoAceita = null, int Giro = 0, bool SoFila = false, bool Repetir = false);
internal sealed record CarrinhoSalvo(string Etapa, float Andado, LugarSalvo[] Linha, Dictionary<string, int> Carga);
internal sealed record TrilhoSalvo(string Tipo, LugarSalvo Celula);
internal sealed record TarefaSalva(string Id, string Tipo, LugarSalvo Destino, LugarSalvo? Assento, string? Item, string? LugarDoCorpo,
    string? Dono, bool Automatica, string Estado, string Motivo, string? Executor, string? Posto, string? Descricao,
    string Categoria, bool Urgente, string? Especie, double? UltimoTeste, double ProximoTeste,
    PecaSalva? Peca = null, int Entregues = 0, string? Propria = null, int? Setor = null, string? Servico = null, int? Degrau = null, bool Demolir = false, bool Deixar = false);
internal sealed record GelmoSalvo(string Id, string Nome, LugarSalvo Celula, PontoSalvo Posicao, string Motivo,
    bool Nadando, bool Caindo, float Vida, string? Inimigo, bool Desmaiado, bool Ferido, bool LutaOrdenada,
    float Golpe, double DesmaiadoAte, double SemLutarAte, double ProximoDescanso, float VelocidadeDeQueda,
    float InicioDaQueda, bool Tonto, double TontoAte, float Saciedade, string MotivoDaFome, double ProximaRefeicao, float Trabalho,
    int Flechas = 0, string? TipoDeFlecha = null, LugarSalvo? Guarda = null, float Levantada = 1f, int? Setor = null, bool Parado = false, bool Segurando = false, bool Recolhendo = false, double Espera = 0,
    string? Postura = null, bool Avancando = false, LugarSalvo? Voltar = null);
internal sealed record FlechaSalva(string Tipo, PontoSalvo De, string Alvo, float Dano, float Voo, float Falta, float Atravessa = 0f);
internal sealed record OcoSalvo(string Id, LugarSalvo Saida, LugarSalvo Celula, PontoSalvo Posicao, float Vida,
    bool ComCoracao, bool DaOnda, float Tempo, float Perdido, double ProximaBusca,
    float VidaCheia = 250f, float Dano = 10f, double GrudadoAte = 0, string Tipo = "base:vulto", double ProximaPedrada = 0, int? Mae = null, double AbreEm = 0,
    float? InicioDaQueda = null, float VelocidadeDeQueda = 0f);
internal sealed record PedraSalva(PontoSalvo De, PontoSalvo Para, float Dano, float Voo, float Tempo, string DeQuem,
    string DeTipo = "base:fundeiro", string? Cria = null, float Obra = 0f, bool DaOnda = false, LugarSalvo? Saida = null);
internal sealed record EntradaSalva(string Borda, LugarSalvo Celula);
internal sealed record OndaSalva(int Noite, int Quantidade, EntradaSalva[] Entradas, int Entraram, long ProximaEntradaTick, bool Cancelada, string? Motivo);
internal sealed record QuedaSalva(string Id, string Bloco, int X, int Z, float Altura, float Velocidade, float Tombo, int Material = 1);
internal sealed record DanoSalvo(LugarSalvo Celula, float Dano);
internal sealed record EscadaSalva(LugarSalvo Celula, double Uso);
internal sealed record PrioridadeSalva(string Categoria, string Prioridade);
internal sealed record SetorSalvo(int Id, string Tipo, string Nome, string Prioridade, bool Ajudam, bool Ativo, Dictionary<string, int> Feitos, Dictionary<string, int> Gastos,
    BuracoSalvo? Buraco = null, TunelSalvo? Tunel = null);
internal sealed record BuracoSalvo(LugarSalvo Menor, LugarSalvo Maior, int Lado, LugarSalvo EscadaMenor, LugarSalvo EscadaMaior, int[] Chao);
internal sealed record TunelSalvo(int Largura, TrechoSalvo[] Trechos);
internal sealed record TrechoSalvo(LugarSalvo Entrada, int Dx, int Dz, int Passo, int Comprimento);
internal sealed record MarcosSalvos(Dictionary<string, int> Contadores, string[] Cumpridos);
internal sealed record SobraSalva(string Bloco, float Quantidade);

internal sealed record PecaSalva(string Id, string Forma, string Material, LugarSalvo Ancora, int Rot, bool Espelho);

// Pecas pode faltar: partidas salvas antes dos formatos de bloco continuam abrindo.
// OndasVencidas também: sem ela, valem as noites de ataque que já passaram.
internal sealed record DadosPartida(CabecalhoSalvo Cabecalho, MundoSalvo Mundo, AguaSalva Agua, long Tick, int ProximoId,
    long? DeslocamentoCalendario, int UltimoDia, int OcosQueVieram, bool Acabou, PlantaSalva[] Plantas,
    ItemSalvo[] Itens, GelmoSalvo[] Gelmos, PostoSalvo[] Postos, PonteSalva[] Pontes, TarefaSalva[] Tarefas,
    OcoSalvo[] Ocos, QuedaSalva[] Quedas, DanoSalvo[] Danos, EscadaSalva[] Escadas, PrioridadeSalva[] Prioridades,
    SobraSalva[] Sobras, OndaSalva? Onda, CameraSalva? Camera, PecaSalva[]? Pecas = null,
    int? OndasVencidas = null, FlechaSalva[]? Flechas = null, PedraSalva[]? Pedras = null, TrilhoSalvo[]? Trilhos = null,
    SetorSalvo[]? Setores = null, string? NomeDoMundo = null, MarcosSalvos? Marcos = null, PecaSalva[]? Finas = null);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(DadosPartida))]
internal partial class JsonPartida : JsonSerializerContext;
