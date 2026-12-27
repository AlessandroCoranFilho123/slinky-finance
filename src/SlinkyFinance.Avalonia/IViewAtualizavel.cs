namespace SlinkyFinance.Avalonia;

/// <summary>Views que sabem se recarregar após diálogos ou troca de tema
/// (equivalente ao <c>IViewAtualizavel</c> WPF).</summary>
public interface IViewAtualizavel
{
    void Atualizar();
}
