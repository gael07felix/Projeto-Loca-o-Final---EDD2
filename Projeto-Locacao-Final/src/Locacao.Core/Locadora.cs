namespace Locacao.Core;

/// <summary>Regras de negócio e controle de fila (FIFO) e pilha (LIFO).</summary>
public sealed class Locadora
{
    private readonly Dictionary<int, TipoEquipamento> _tipos = new();
    private readonly Dictionary<string, Equipamento> _equipamentos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, Queue<string>> _filas = new();
    private readonly Dictionary<int, ContratoLocacao> _contratos = new();
    private readonly Dictionary<int, decimal> _valorContratado = new();
    private int _proximoTipo = 1;
    private int _proximoContrato = 1;

    public IReadOnlyCollection<TipoEquipamento> Tipos => _tipos.Values.OrderBy(t => t.Id).ToArray();
    public IReadOnlyCollection<ContratoLocacao> Contratos => _contratos.Values.OrderBy(c => c.Numero).ToArray();
    public IReadOnlyCollection<Equipamento> Equipamentos => _equipamentos.Values.OrderBy(e => e.Patrimonio).ToArray();
    public int ProximoNumeroTipo => _proximoTipo;
    public int ProximoNumeroContrato => _proximoContrato;

    public TipoEquipamento CadastrarTipo(string descricao, decimal valorDiaria)
    {
        if (string.IsNullOrWhiteSpace(descricao)) throw new ArgumentException("Informe a descrição do tipo.");
        if (valorDiaria <= 0) throw new ArgumentException("O valor diário deve ser maior que zero.");
        var tipo = new TipoEquipamento(_proximoTipo++, descricao.Trim(), valorDiaria);
        _tipos.Add(tipo.Id, tipo);
        _filas.Add(tipo.Id, new Queue<string>());
        return tipo;
    }

    public Equipamento CadastrarEquipamento(int tipoId, string patrimonio, bool avariado)
    {
        ObterTipo(tipoId);
        if (string.IsNullOrWhiteSpace(patrimonio)) throw new ArgumentException("Informe o patrimônio.");
        patrimonio = patrimonio.Trim();
        if (_equipamentos.ContainsKey(patrimonio)) throw new InvalidOperationException("Patrimônio já cadastrado.");
        var item = new Equipamento(patrimonio, tipoId, avariado);
        _equipamentos.Add(item.Patrimonio, item);
        if (!avariado) _filas[tipoId].Enqueue(item.Patrimonio);
        return item;
    }

    public TipoEquipamento ObterTipo(int id) => _tipos.TryGetValue(id, out var tipo)
        ? tipo : throw new KeyNotFoundException("Tipo não encontrado.");

    public Equipamento ObterEquipamento(string patrimonio) => _equipamentos.TryGetValue(patrimonio, out var item)
        ? item : throw new KeyNotFoundException("Equipamento não encontrado.");

    public ContratoLocacao ObterContrato(int numero) => _contratos.TryGetValue(numero, out var contrato)
        ? contrato : throw new KeyNotFoundException("Contrato não encontrado.");

    public IReadOnlyList<Equipamento> ItensDoTipo(int tipoId) => _equipamentos.Values
        .Where(e => e.TipoId == tipoId).OrderBy(e => e.Patrimonio).ToArray();

    public IReadOnlyList<string> FilaDisponibilidade(int tipoId)
    {
        ObterTipo(tipoId);
        return _filas[tipoId].ToArray();
    }

    public int QuantidadeDisponivel(int tipoId) => FilaDisponibilidade(tipoId).Count;

    public ContratoLocacao RegistrarContrato(string cliente, DateOnly saida, DateOnly retorno,
        IEnumerable<ItemSolicitado> solicitacoes)
    {
        if (string.IsNullOrWhiteSpace(cliente)) throw new ArgumentException("Informe o cliente.");
        if (retorno < saida) throw new ArgumentException("O retorno não pode anteceder a saída.");
        var itens = solicitacoes?.ToList() ?? throw new ArgumentNullException(nameof(solicitacoes));
        if (itens.Count == 0) throw new ArgumentException("O contrato precisa de pelo menos um tipo.");
        if (itens.Any(i => i.Quantidade <= 0)) throw new ArgumentException("As quantidades devem ser positivas.");
        if (itens.GroupBy(i => i.TipoId).Any(g => g.Count() > 1))
            throw new ArgumentException("Informe cada tipo uma única vez.");
        foreach (var item in itens) ObterTipo(item.TipoId);

        var contrato = new ContratoLocacao(_proximoContrato++, cliente.Trim(), saida, retorno, itens);
        _contratos.Add(contrato.Numero, contrato);
        // Congelamos os preços no momento do registro, mesmo que o catálogo mude.
        _valorContratado[contrato.Numero] = itens.Sum(i => i.Quantidade * _tipos[i.TipoId].ValorDiaria);
        return contrato;
    }

    public ResultadoLiberacao LiberarContrato(int numero)
    {
        var contrato = ObterContrato(numero);
        if (contrato.Situacao != SituacaoContrato.Pendente)
            throw new InvalidOperationException("Este contrato já foi liberado.");

        // Valida tudo antes de retirar qualquer patrimônio: liberação atômica.
        foreach (var pedido in contrato.Solicitacoes)
            if (_filas[pedido.TipoId].Count < pedido.Quantidade)
                throw new InvalidOperationException(
                    $"Estoque insuficiente de {_tipos[pedido.TipoId].Descricao}: solicitado {pedido.Quantidade}, " +
                    $"disponível {_filas[pedido.TipoId].Count}.");

        var liberados = new List<string>();
        foreach (var pedido in contrato.Solicitacoes)
        {
            for (int i = 0; i < pedido.Quantidade; i++)
            {
                var patrimonio = _filas[pedido.TipoId].Dequeue();
                var item = _equipamentos[patrimonio];
                item.EmLocacao = true;
                contrato.ItensLiberados.Push(patrimonio);
                liberados.Add(patrimonio);
            }
        }
        contrato.Situacao = SituacaoContrato.Liberado;
        return new ResultadoLiberacao(numero, liberados);
    }

    public ResultadoDevolucao DevolverProximo(int numero, bool avariado, DateOnly dataEfetiva)
    {
        var contrato = ObterContrato(numero);
        if (contrato.Situacao != SituacaoContrato.Liberado || contrato.ItensLiberados.Count == 0)
            throw new InvalidOperationException("Contrato sem itens disponíveis para devolução.");
        if (dataEfetiva < contrato.DataSaida)
            throw new ArgumentException("A devolução não pode ocorrer antes da data prevista de saída.");

        string patrimonio = contrato.ItensLiberados.Pop();
        var equipamento = _equipamentos[patrimonio];
        equipamento.EmLocacao = false;
        equipamento.Avariado = avariado;
        if (!avariado) _filas[equipamento.TipoId].Enqueue(patrimonio);

        bool concluido = contrato.ItensLiberados.Count == 0;
        decimal total = 0;
        int dias = 0;
        if (concluido)
        {
            // Diárias inclusivas: saída 01, devolução 03 = três diárias.
            // Se houver devolução antecipada, cobra as diárias efetivamente utilizadas.
            dias = dataEfetiva.DayNumber - contrato.DataSaida.DayNumber + 1;
            total = dias * _valorContratado[contrato.Numero];
            _contratos.Remove(contrato.Numero);
            _valorContratado.Remove(contrato.Numero);
        }
        return new ResultadoDevolucao(patrimonio, avariado, concluido, total, dias,
            contrato.ItensLiberados.Count);
    }

    public decimal ValorDiarioContrato(int numero)
    {
        ObterContrato(numero);
        return _valorContratado[numero];
    }

    public decimal ValorPrevistoContrato(int numero)
    {
        var c = ObterContrato(numero);
        int dias = c.DataRetornoPrevisto.DayNumber - c.DataSaida.DayNumber + 1;
        return dias * _valorContratado[numero];
    }

    // Exportação/importação para persistência sem expor os dicionários mutáveis.
    public EstadoLocadora Exportar() => new()
    {
        ProximoTipo = _proximoTipo,
        ProximoContrato = _proximoContrato,
        Tipos = _tipos.Values.OrderBy(t => t.Id).ToList(),
        Equipamentos = _equipamentos.Values.Select(e => new EquipamentoPersistido(
            e.Patrimonio, e.TipoId, e.Avariado, e.EmLocacao)).ToList(),
        Filas = _filas.ToDictionary(p => p.Key, p => p.Value.ToList()),
        Contratos = _contratos.Values.Select(c => new ContratoPersistido(c.Numero, c.Cliente,
            c.DataSaida, c.DataRetornoPrevisto, c.Situacao, c.Solicitacoes.ToList(),
            c.ItensLiberados.ToList(), _valorContratado[c.Numero])).ToList()
    };

    public static Locadora Importar(EstadoLocadora estado)
    {
        ArgumentNullException.ThrowIfNull(estado);
        var locadora = new Locadora();
        foreach (var tipo in estado.Tipos)
        {
            if (tipo.Id <= 0 || tipo.ValorDiaria <= 0 || string.IsNullOrWhiteSpace(tipo.Descricao))
                throw new InvalidDataException("Tipo inválido no arquivo de dados.");
            locadora._tipos.Add(tipo.Id, tipo);
            locadora._filas.Add(tipo.Id, new Queue<string>());
        }
        foreach (var item in estado.Equipamentos)
        {
            if (!locadora._tipos.ContainsKey(item.TipoId) || string.IsNullOrWhiteSpace(item.Patrimonio)
                || (item.Avariado && item.EmLocacao))
                throw new InvalidDataException("Item inválido no arquivo de dados.");
            var equipamento = new Equipamento(item.Patrimonio, item.TipoId, item.Avariado)
            { EmLocacao = item.EmLocacao };
            locadora._equipamentos.Add(equipamento.Patrimonio, equipamento);
        }
        var naFila = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (tipoId, fila) in estado.Filas)
        {
            if (!locadora._filas.ContainsKey(tipoId)) throw new InvalidDataException("Fila sem tipo.");
            foreach (string patrimonio in fila)
            {
                if (!locadora._equipamentos.TryGetValue(patrimonio, out var item)
                    || item.TipoId != tipoId || item.Avariado || item.EmLocacao || !naFila.Add(patrimonio))
                    throw new InvalidDataException("Fila de disponibilidade inconsistente.");
                locadora._filas[tipoId].Enqueue(patrimonio);
            }
        }
        foreach (var item in locadora._equipamentos.Values)
            if (!item.Avariado && !item.EmLocacao && !naFila.Contains(item.Patrimonio))
                throw new InvalidDataException("Equipamento disponível fora da fila.");

        var emPilha = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dados in estado.Contratos)
        {
            if (dados.Numero <= 0 || string.IsNullOrWhiteSpace(dados.Cliente)
                || dados.Retorno < dados.Saida || dados.ValorDiario <= 0
                || dados.Solicitacoes.Count == 0 || dados.Solicitacoes.Any(s => s.Quantidade <= 0)
                || dados.Solicitacoes.Select(s => s.TipoId).Distinct().Count() != dados.Solicitacoes.Count
                || dados.Solicitacoes.Any(s => !locadora._tipos.ContainsKey(s.TipoId)))
                throw new InvalidDataException("Contrato inválido no arquivo de dados.");
            var contrato = new ContratoLocacao(dados.Numero, dados.Cliente, dados.Saida,
                dados.Retorno, dados.Solicitacoes) { Situacao = dados.Situacao };
            if ((dados.Situacao == SituacaoContrato.Pendente && dados.PilhaTopoPrimeiro.Count != 0)
                || (dados.Situacao == SituacaoContrato.Liberado && dados.PilhaTopoPrimeiro.Count == 0))
                throw new InvalidDataException("Situação de contrato inválida.");
            foreach (var patrimonio in dados.PilhaTopoPrimeiro.AsEnumerable().Reverse())
            {
                if (!locadora._equipamentos.TryGetValue(patrimonio, out var item)
                    || !item.EmLocacao || !emPilha.Add(patrimonio))
                    throw new InvalidDataException("Pilha de contrato inconsistente.");
                contrato.ItensLiberados.Push(patrimonio);
            }
            locadora._contratos.Add(contrato.Numero, contrato);
            locadora._valorContratado.Add(contrato.Numero, dados.ValorDiario);
        }
        if (locadora._equipamentos.Values.Any(e => e.EmLocacao && !emPilha.Contains(e.Patrimonio)))
            throw new InvalidDataException("Equipamento locado sem contrato.");
        locadora._proximoTipo = estado.ProximoTipo;
        locadora._proximoContrato = estado.ProximoContrato;
        if (locadora._proximoTipo <= locadora._tipos.Keys.DefaultIfEmpty(0).Max()
            || locadora._proximoContrato <= locadora._contratos.Keys.DefaultIfEmpty(0).Max())
            throw new InvalidDataException("Sequências de identificação inválidas.");
        return locadora;
    }
}
