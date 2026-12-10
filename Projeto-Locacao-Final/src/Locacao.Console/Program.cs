using System.Globalization;
using Locacao.Core;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");

string arquivo = Path.Combine(Environment.CurrentDirectory, "dados", "locacoes.json");
Locadora locadora;
try
{
    locadora = Persistencia.Carregar(arquivo);
}
catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException
    or ArgumentException or InvalidOperationException or KeyNotFoundException)
{
    Console.Error.WriteLine($"Falha ao carregar os dados: {ex.Message}");
    Console.Error.WriteLine("Faça backup/corrija o arquivo dados/locacoes.json. Nenhum arquivo será sobrescrito.");
    return;
}

while (true)
{
    Console.WriteLine("\n===============================================");
    Console.WriteLine("    SISTEMA DE LOCAÇÃO DE EQUIPAMENTOS");
    Console.WriteLine("===============================================");
    Console.WriteLine("1 - Cadastrar tipo de equipamento");
    Console.WriteLine("2 - Consultar tipo de equipamento e seus itens");
    Console.WriteLine("3 - Cadastrar equipamento (patrimônio)");
    Console.WriteLine("4 - Registrar contrato de locação");
    Console.WriteLine("5 - Consultar contratos de locação");
    Console.WriteLine("6 - Liberar contrato de locação");
    Console.WriteLine("7 - Consultar contratos liberados e seus itens");
    Console.WriteLine("8 - Devolver equipamentos de contrato liberado");
    Console.WriteLine("0 - Sair");

    var opcao = LerInteiro("Opção: ", 0, 8);
    if (opcao == 0) break;
    try
    {
        switch (opcao)
        {
            case 1: CadastrarTipo(); break;
            case 2: ConsultarTipos(); break;
            case 3: CadastrarEquipamento(); break;
            case 4: RegistrarContrato(); break;
            case 5: ConsultarContratos(false); break;
            case 6: LiberarContrato(); break;
            case 7: ConsultarContratos(true); break;
            case 8: Devolver(); break;
        }
        // Após cada ação, inclusive consulta. Na devolução salva a cada item separadamente.
        Persistencia.Salvar(arquivo, locadora);
    }
    catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException
        or InvalidOperationException or IOException or UnauthorizedAccessException)
    {
        Console.WriteLine($"\nATENÇÃO: {ex.Message}");
    }
}

void CadastrarTipo()
{
    var descricao = LerTexto("Descrição (ex.: Notebook): ");
    decimal preco = LerDecimalPositivo("Valor da diária (R$): ");
    var tipo = locadora.CadastrarTipo(descricao, preco);
    Console.WriteLine($"Tipo cadastrado com ID {tipo.Id}.");
}

void ConsultarTipos()
{
    if (locadora.Tipos.Count == 0) { Console.WriteLine("Nenhum tipo cadastrado."); return; }
    foreach (var tipo in locadora.Tipos)
    {
        Console.WriteLine($"\n[{tipo.Id}] {tipo.Descricao} - {tipo.ValorDiaria:C} por dia");
        var fila = locadora.FilaDisponibilidade(tipo.Id);
        Console.WriteLine($"  Disponíveis: {fila.Count} | Ordem da fila: " +
            (fila.Count > 0 ? string.Join(" > ", fila) : "vazia"));
        foreach (var item in locadora.ItensDoTipo(tipo.Id))
        {
            string situacao = item.Avariado ? "AVARIADO" : item.EmLocacao ? "LOCADO" : "DISPONÍVEL";
            Console.WriteLine($"  - Patrimônio {item.Patrimonio}: {situacao}");
        }
    }
}

void CadastrarEquipamento()
{
    MostrarCatalogo();
    int tipoId = LerInteiro("ID do tipo: ", 1);
    string patrimonio = LerTexto("Identificação de patrimônio: ");
    bool avariado = LerSimNao("O equipamento está avariado? (S/N): ");
    var equipamento = locadora.CadastrarEquipamento(tipoId, patrimonio, avariado);
    Console.WriteLine($"Patrimônio {equipamento.Patrimonio} cadastrado.");
}

void RegistrarContrato()
{
    if (locadora.Tipos.Count == 0) { Console.WriteLine("Cadastre um tipo primeiro."); return; }
    string cliente = LerTexto("Nome ou identificação do cliente: ");
    var saida = LerData("Data agendada de saída (dd/MM/aaaa): ");
    var retorno = LerData("Data prevista de retorno (dd/MM/aaaa): ");
    MostrarCatalogo();
    var solicitacoes = new List<ItemSolicitado>();
    while (true)
    {
        int tipoId = LerInteiro("ID do tipo a solicitar (0 para concluir): ", 0);
        if (tipoId == 0) break;
        locadora.ObterTipo(tipoId);
        if (solicitacoes.Any(s => s.TipoId == tipoId))
        {
            Console.WriteLine("Esse tipo já está na lista.");
            continue;
        }
        int qtd = LerInteiro("Quantidade solicitada: ", 1);
        solicitacoes.Add(new ItemSolicitado(tipoId, qtd));
        Console.WriteLine("Tipo incluído.");
    }
    var contrato = locadora.RegistrarContrato(cliente, saida, retorno, solicitacoes);
    Console.WriteLine($"Contrato #{contrato.Numero} registrado. Valor previsto: " +
        $"{locadora.ValorPrevistoContrato(contrato.Numero):C}.");
    Console.WriteLine("Observação: a disponibilidade é conferida no momento da liberação.");
}

void ConsultarContratos(bool apenasLiberados)
{
    var contratos = locadora.Contratos
        .Where(c => !apenasLiberados || c.Situacao == SituacaoContrato.Liberado).ToArray();
    if (contratos.Length == 0) { Console.WriteLine("Nenhum contrato encontrado."); return; }
    foreach (var contrato in contratos)
    {
        Console.WriteLine($"\nContrato #{contrato.Numero} | Cliente: {contrato.Cliente}");
        Console.WriteLine($"Saída: {contrato.DataSaida:dd/MM/yyyy} | " +
            $"Retorno previsto: {contrato.DataRetornoPrevisto:dd/MM/yyyy} | " +
            $"Situação: {contrato.Situacao}");
        Console.WriteLine($"Diária contratada: {locadora.ValorDiarioContrato(contrato.Numero):C} | " +
            $"Total previsto: {locadora.ValorPrevistoContrato(contrato.Numero):C}");
        foreach (var pedido in contrato.Solicitacoes)
            Console.WriteLine($"  - {locadora.ObterTipo(pedido.TipoId).Descricao}: {pedido.Quantidade} unidade(s)");
        if (contrato.Situacao == SituacaoContrato.Liberado)
        {
            Console.WriteLine("  Itens ainda pendentes de devolução (TOPO DA PILHA primeiro):");
            foreach (var patrimonio in contrato.ItensLiberados)
                Console.WriteLine($"    -> {patrimonio}");
        }
    }
}

void LiberarContrato()
{
    ConsultarContratos(false);
    int numero = LerInteiro("Número do contrato a liberar: ", 1);
    var resultado = locadora.LiberarContrato(numero);
    Console.WriteLine($"Contrato #{resultado.NumeroContrato} liberado.");
    Console.WriteLine("Ordem de retirada do estoque: " + string.Join(" > ", resultado.Patrimonios));
    Console.WriteLine("Na devolução, a pilha será desempilhada na ordem inversa (LIFO).");
}

void Devolver()
{
    ConsultarContratos(true);
    int numero = LerInteiro("Número do contrato liberado: ", 1);
    var contrato = locadora.ObterContrato(numero);
    if (contrato.Situacao != SituacaoContrato.Liberado)
        throw new InvalidOperationException("O contrato ainda não foi liberado.");
    var data = LerData("Data efetiva da devolução (dd/MM/aaaa): ");
    if (data < contrato.DataSaida)
        throw new ArgumentException("A devolução não pode anteceder a data de saída.");

    Console.WriteLine("Cada patrimônio deve ser devolvido na ordem do topo da pilha.");
    Console.WriteLine("Use 'N' em continuar para deixar a devolução parcial e retomar depois.");
    while (contrato.ItensLiberados.Count > 0)
    {
        if (!LerSimNao("Devolver o próximo patrimônio? (S/N): ")) break;
        Console.WriteLine($"Próximo item: {contrato.ItensLiberados.Peek()}");
        bool avariado = LerSimNao("O item voltou avariado? (S/N): ");
        var resultado = locadora.DevolverProximo(numero, avariado, data);
        Persistencia.Salvar(arquivo, locadora);
        Console.WriteLine($"Recebido: {resultado.Patrimonio} | " +
            (avariado ? "AVARIADO (fora da fila)" : "OK (fim da fila)"));
        if (resultado.ContratoConcluido)
        {
            Console.WriteLine("\n========== FECHAMENTO DA LOCAÇÃO ==========");
            Console.WriteLine($"Contrato: #{numero} | Cliente: {contrato.Cliente}");
            Console.WriteLine($"Diárias cobradas: {resultado.DiasCobrados}");
            Console.WriteLine($"VALOR TOTAL DEVIDO: {resultado.ValorTotal:C}");
            Console.WriteLine("Contrato concluído e removido dos controles ativos.");
            Console.WriteLine("===========================================");
        }
        else Console.WriteLine($"Ainda faltam {resultado.ItensRestantes} item(ns).");
    }
}

void MostrarCatalogo()
{
    Console.WriteLine("\nTipos cadastrados:");
    foreach (var tipo in locadora.Tipos)
        Console.WriteLine($"  [{tipo.Id}] {tipo.Descricao} | {tipo.ValorDiaria:C}/dia | " +
            $"{locadora.QuantidadeDisponivel(tipo.Id)} disponível(is)");
}

int LerInteiro(string prompt, int minimo, int maximo = int.MaxValue)
{
    while (true)
    {
        Console.Write(prompt);
        if (int.TryParse(Console.ReadLine(), out var numero) && numero >= minimo && numero <= maximo)
            return numero;
        Console.WriteLine($"Informe um número inteiro de {minimo} até {maximo}.");
    }
}

string LerTexto(string prompt)
{
    while (true)
    {
        Console.Write(prompt);
        string? valor = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(valor)) return valor.Trim();
        Console.WriteLine("Esse campo é obrigatório.");
    }
}

decimal LerDecimalPositivo(string prompt)
{
    while (true)
    {
        Console.Write(prompt);
        var entrada = Console.ReadLine();
        if (decimal.TryParse(entrada, NumberStyles.Number, CultureInfo.GetCultureInfo("pt-BR"), out var valor)
            && valor > 0) return valor;
        Console.WriteLine("Informe um valor positivo (ex.: 89,90).");
    }
}

DateOnly LerData(string prompt)
{
    while (true)
    {
        Console.Write(prompt);
        if (DateOnly.TryParseExact(Console.ReadLine(), "dd/MM/yyyy",
            CultureInfo.GetCultureInfo("pt-BR"), DateTimeStyles.None, out var data)) return data;
        Console.WriteLine("Data inválida. Use dd/MM/aaaa.");
    }
}

bool LerSimNao(string prompt)
{
    while (true)
    {
        Console.Write(prompt);
        string? resposta = Console.ReadLine()?.Trim().ToUpperInvariant();
        if (resposta == "S") return true;
        if (resposta == "N") return false;
        Console.WriteLine("Digite S ou N.");
    }
}
