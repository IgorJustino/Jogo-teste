using Simulacao.Salvamento;

namespace Simulacao.Terreno;

public sealed partial class Agua
{
    internal AguaSalva TirarRetrato() => new(_nivel, _ha, (byte[])_leito.Clone(), (byte[])_teto.Clone(),
        (float[])_prof.Clone(), (float[])_paraX.Clone(), (float[])_paraZ.Clone(), (byte[])_pisoMinimo.Clone(),
        _nascente.ToArray(), _foz.ToArray(), _x0, _x1);

    internal void Restaurar(AguaSalva salva)
    {
        var total = _largura * _fundo;
        if (salva.Leito.Length != total || salva.Teto.Length != total || salva.Profundidades.Length != total ||
            salva.ParaX.Length != total || salva.ParaZ.Length != total || salva.PisoMinimo.Length != total)
            throw new FormatException("Água: quantidade de colunas inválida.");
        for (var i = 0; i < total; i++)
            if (salva.Leito[i] > salva.Teto[i] || salva.Teto[i] > _mundo.Altura || salva.PisoMinimo[i] > _mundo.Altura ||
                !float.IsFinite(salva.Profundidades[i]) || salva.Profundidades[i] < 0 || salva.Profundidades[i] > _mundo.Altura + SubidaMaxima ||
                !float.IsFinite(salva.ParaX[i]) || Math.Abs(salva.ParaX[i]) > _mundo.Altura * VelocidadeMaxima ||
                !float.IsFinite(salva.ParaZ[i]) || Math.Abs(salva.ParaZ[i]) > _mundo.Altura * VelocidadeMaxima)
                throw new FormatException("Água: nível ou vazão inválida.");
        for (var z = 0; z < _fundo; z++)
            if (salva.ParaX[_largura - 1 + _largura * z] != 0)
                throw new FormatException("Água: vazão X saindo do mapa.");
        for (var x = 0; x < _largura; x++)
            if (salva.ParaZ[x + _largura * (_fundo - 1)] != 0)
                throw new FormatException("Água: vazão Z saindo do mapa.");
        if (salva.X0 < 0 || salva.X0 > _largura || salva.X1 < -1 || salva.X1 >= _largura ||
            salva.Nascente.Any(i => i < 0 || i >= _largura) || salva.Foz.Any(i => i < total - _largura || i >= total) ||
            salva.Nascente.Distinct().Count() != salva.Nascente.Length || salva.Foz.Distinct().Count() != salva.Foz.Length)
            throw new FormatException("Água: nascente, foz ou faixa fora do mapa.");
        _mundo.BlocoMudou -= AoMudarBloco;
        _ha = salva.Ativa;
        if (_ha) _mundo.BlocoMudou += AoMudarBloco;
        salva.Leito.CopyTo(_leito, 0);
        salva.Teto.CopyTo(_teto, 0);
        salva.Profundidades.CopyTo(_prof, 0);
        salva.ParaX.CopyTo(_paraX, 0);
        salva.ParaZ.CopyTo(_paraZ, 0);
        salva.PisoMinimo.CopyTo(_pisoMinimo, 0);
        _nascente.Clear(); _nascente.AddRange(salva.Nascente);
        _foz.Clear(); _foz.AddRange(salva.Foz);
        (_x0, _x1) = (salva.X0, salva.X1);
    }
}
