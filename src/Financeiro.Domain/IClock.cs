namespace Financeiro.Domain;

/// <summary>
/// Relógio injetável que fornece o "hoje" no fuso America/Sao_Paulo (C-30, D-13).
/// </summary>
public interface IClock
{
    DateOnly Hoje();
}
