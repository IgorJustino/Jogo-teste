using System.Collections.Generic;
using System.Linq;
using Godot;
using Simulacao.Colonia;
using Simulacao.Terreno;

namespace Jogo;

// Mover, copiar e repetir o que está marcado para construir. Com o projeto na mão, a silhueta segue o cursor.
public partial class Controles
{
    private enum Jeito { Mover, Copiar, Repetir }

    private IReadOnlyList<Peca>? _projeto;
    private IReadOnlyList<Tarefa> _obrasDoProjeto = [];
    private IReadOnlyList<Peca> _copiado = [];
    private Jeito _jeito;
    private Celula _cantoDoProjeto;
    private int _subirProjeto;
    private PlanoDePecas? _planoDoProjeto;
    private Vector3I? _sobProjeto;

    private IReadOnlyList<Tarefa> ObrasParaMudar => [.. _tarefasEscolhidas.Where(t => t.Tipo == TipoTarefa.Construir)];

    private void CopiarEscolha(Colonia colonia)
    {
        _copiado = colonia.CopiarProjeto(ObrasParaMudar);
        _aviso.Text = $"{_copiado.Count} peça(s) copiada(s). Ctrl+V cola";
    }

    private void PegarProjeto(Colonia colonia, Jeito jeito, IReadOnlyList<Peca> pecas)
    {
        if (pecas.Count == 0) return;
        var obras = ObrasParaMudar;
        Empunhar(Ferramenta.Nenhuma, 1);
        var celulas = pecas.SelectMany(p => p.Celulas).ToList();
        (_projeto, _obrasDoProjeto, _jeito, _subirProjeto, _planoDoProjeto) = (pecas, jeito == Jeito.Mover ? obras : [], jeito, 0, null);
        _cantoDoProjeto = new Celula(celulas.Min(c => c.X), celulas.Min(c => c.Y), celulas.Min(c => c.Z));
        _aviso.Text = jeito switch
        {
            Jeito.Mover => "Mover: clique onde o projeto deve ficar. R e F sobem e descem, botão direito desiste",
            Jeito.Copiar => "Copiar: cada clique põe uma cópia. R e F sobem e descem, botão direito encerra",
            _ => "Repetir: leve o cursor até onde as cópias devem chegar e clique. R repete para cima",
        };
        _sons.Confirmar();
    }

    private void LargarProjeto()
    {
        (_projeto, _planoDoProjeto, _previaDasVigas.Visible, _motivo.Visible) = (null, null, false, false);
    }

    /// <summary>Com o projeto na mão, o mouse e as teclas são dele. Devolve true se o evento foi usado.</summary>
    private bool MexerNoProjeto(Colonia colonia, InputEvent evento)
    {
        switch (evento)
        {
            case InputEventMouseMotion movimento when (movimento.ButtonMask & MouseButtonMask.Middle) == 0:
                _cursor = movimento.Position;
                _sobProjeto = Empilhar(colonia, movimento.Position)?.Celula;
                MostrarProjeto(colonia);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } clique:
                _sobProjeto = Empilhar(colonia, clique.Position)?.Celula;
                MostrarProjeto(colonia);
                PorProjeto(colonia);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
                LargarProjeto();
                return true;
            case InputEventKey { Pressed: true } tecla:
                switch (tecla.PhysicalKeycode)
                {
                    case Key.R: _subirProjeto++; break;
                    case Key.F: _subirProjeto--; break;
                    case Key.Escape: LargarProjeto(); return true;
                    default: return false;
                }
                MostrarProjeto(colonia);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Os deslocamentos: um, até o cursor; repetindo, um para cada cópia que cabe até lá.</summary>
    private List<Celula> Passos(Vector3I sob)
    {
        var celulas = _projeto!.SelectMany(p => p.Celulas).ToList();
        var (dx, dz) = (sob.X - _cantoDoProjeto.X, sob.Z - _cantoDoProjeto.Z);
        if (_jeito != Jeito.Repetir) return [new Celula(dx, sob.Y - _cantoDoProjeto.Y + _subirProjeto, dz)];

        var passos = new List<Celula>();
        if (_subirProjeto > 0)
        {
            var alto = celulas.Max(c => c.Y) - _cantoDoProjeto.Y + 1;
            for (var i = 1; i <= _subirProjeto; i++) passos.Add(new Celula(0, alto * i, 0));
            return passos;
        }
        // Na direção em que o cursor se afastou mais, em passos do tamanho do próprio projeto.
        var emX = Mathf.Abs(dx) >= Mathf.Abs(dz);
        var tamanho = emX ? celulas.Max(c => c.X) - _cantoDoProjeto.X + 1 : celulas.Max(c => c.Z) - _cantoDoProjeto.Z + 1;
        var longe = emX ? dx : dz;
        for (var i = 1; i <= Mathf.Min(Mathf.Abs(longe) / tamanho, LadoMaximo); i++)
        {
            var quanto = Mathf.Sign(longe) * tamanho * i;
            passos.Add(emX ? new Celula(quanto, 0, 0) : new Celula(0, 0, quanto));
        }
        return passos;
    }

    private void MostrarProjeto(Colonia colonia)
    {
        if (_projeto is null || _sobProjeto is not { } sob) return;
        _planoDoProjeto = colonia.PlanejarProjeto(_projeto, Passos(sob), _obrasDoProjeto);
        MostrarPreviaDasVigas(_planoDoProjeto);
    }

    private void PorProjeto(Colonia colonia)
    {
        if (_projeto is null || _planoDoProjeto is not { } plano || _sobProjeto is not { } sob) return;
        if (_jeito == Jeito.Mover)
        {
            var motivo = colonia.MoverProjeto(_obrasDoProjeto, Passos(sob)[0]);
            _aviso.Text = motivo == Motivo.Nenhum ? "Projeto movido" : "Aí não cabe: " + motivo.Texto();
            if (motivo != Motivo.Nenhum) return;
            LargarProjeto();
        }
        else
        {
            var postas = colonia.ColarProjeto(plano);
            var fora = plano.Recusadas?.Count ?? 0;
            _aviso.Text = postas == 0 ? "Nenhuma peça cabe aí" : $"{postas} peça(s) marcada(s)" + (fora > 0 ? $", {fora} não couberam" : "");
            if (postas == 0) return;
            if (_jeito == Jeito.Repetir) LargarProjeto();
            else MostrarProjeto(colonia);
        }
        _sons.Confirmar();
        _setores.Atualizar();
    }
}
