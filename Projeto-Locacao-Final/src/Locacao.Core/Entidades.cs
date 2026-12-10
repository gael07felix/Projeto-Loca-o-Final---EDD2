namespace Locacao.Core;

public sealed record TipoEquipamento(int Id, string Descricao, decimal ValorDiaria);

public sealed class Equipamento
{
    public string Patrimonio { get; }
    public int TipoId { get; }
    public bool Avariado { get; internal set; }
    public bool EmLocacao { get; internal set; }

    public Equipamento(string patrimonio, int tipoId, bool avariado = false)
    {
        Patrimonio = patrimonio;
        TipoId = tipoId;
        Avariado = avariado;
    }
}

public sealed record ItemSolicitado(int TipoId, int Quantidade);

public enum SituacaoContrato { Pendente, Liberado }

public sealed class ContratoLocacao
{
    public int Numero { get; }
    public string Cliente { get; }
    public DateOnly DataSaida { get; }
    public DateOnly DataRetornoPrevisto { get; }
    public SituacaoContrato Situacao { get; internal set; }
    public List<ItemSolicitado> Solicitacoes { get; }
    // O último item empilhado é o primeiro a ser devolvido (LIFO).
    public Stack<string> ItensLiberados { get; } = new();

    public ContratoLocacao(int numero, string cliente, DateOnly saida, DateOnly retorno,
        IEnumerable<ItemSolicitado> solicitacoes)
    {
        Numero = numero;
        Cliente = cliente;
        DataSaida = saida;
        DataRetornoPrevisto = retorno;
        Solicitacoes = solicitacoes.ToList();
        Situacao = SituacaoContrato.Pendente;
    }
}

public sealed record ResultadoDevolucao(
    string Patrimonio, bool Avariado, bool ContratoConcluido, decimal ValorTotal,
    int DiasCobrados, int ItensRestantes);

public sealed record ResultadoLiberacao(int NumeroContrato, IReadOnlyList<string> Patrimonios);
