using Locacao.Core;

int aprovados = 0;
int falhas = 0;

Executar("Cadastro e fila FIFO", () =>
{
    var l = new Locadora();
    var t = l.CadastrarTipo("Notebook", 100m);
    l.CadastrarEquipamento(t.Id, "N01", false);
    l.CadastrarEquipamento(t.Id, "N02", false);
    l.CadastrarEquipamento(t.Id, "N03", true);
    Igual("N01,N02", string.Join(",", l.FilaDisponibilidade(t.Id)));
    Igual(3, l.ItensDoTipo(t.Id).Count);
});

Executar("Liberação e devolução em pilha LIFO", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Ana", Data(1), Data(3), new[] { new ItemSolicitado(tipo, 2) });
    var itens = l.LiberarContrato(c.Numero);
    Igual("N01,N02", string.Join(",", itens.Patrimonios));
    Igual("N02", l.ObterContrato(c.Numero).ItensLiberados.Peek());
    var primeira = l.DevolverProximo(c.Numero, false, Data(3));
    Igual("N02", primeira.Patrimonio);
    Igual(false, primeira.ContratoConcluido);
    Igual("N03,N02", string.Join(",", l.FilaDisponibilidade(tipo)));
    var ultima = l.DevolverProximo(c.Numero, false, Data(3));
    Igual("N01", ultima.Patrimonio);
    Igual(true, ultima.ContratoConcluido);
    Igual(600m, ultima.ValorTotal);
    Igual(3, ultima.DiasCobrados);
    Igual("N03,N02,N01", string.Join(",", l.FilaDisponibilidade(tipo)));
    Igual(0, l.Contratos.Count);
});

Executar("Avaria impede nova locação", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Bia", Data(1), Data(1), new[] { new ItemSolicitado(tipo, 1) });
    l.LiberarContrato(c.Numero);
    l.DevolverProximo(c.Numero, true, Data(1));
    Igual(true, l.ObterEquipamento("N01").Avariado);
    Igual("N02,N03", string.Join(",", l.FilaDisponibilidade(tipo)));
});

Executar("Falta de estoque não altera filas nem contrato", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Carlos", Data(1), Data(2),
        new[] { new ItemSolicitado(tipo, 4) });
    Lanca<InvalidOperationException>(() => l.LiberarContrato(c.Numero));
    Igual("N01,N02,N03", string.Join(",", l.FilaDisponibilidade(tipo)));
    Igual(SituacaoContrato.Pendente, c.Situacao);
    Igual(0, c.ItensLiberados.Count);
});

Executar("Validações de cadastro, datas e duplicidade", () =>
{
    var (l, tipo) = Preparar();
    Lanca<InvalidOperationException>(() => l.CadastrarEquipamento(tipo, "n01", false));
    Lanca<ArgumentException>(() => l.RegistrarContrato("x", Data(3), Data(1),
        new[] { new ItemSolicitado(tipo, 1) }));
    Lanca<ArgumentException>(() => l.RegistrarContrato("x", Data(1), Data(2),
        new[] { new ItemSolicitado(tipo, 1), new ItemSolicitado(tipo, 1) }));
});

Executar("Valor previsto e antecipação", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Debora", Data(1), Data(5), new[] { new ItemSolicitado(tipo, 1) });
    Igual(100m, l.ValorDiarioContrato(c.Numero));
    Igual(500m, l.ValorPrevistoContrato(c.Numero));
    l.LiberarContrato(c.Numero);
    Igual(200m, l.DevolverProximo(c.Numero, false, Data(2)).ValorTotal);
});

Executar("Persistência restaura ordem da pilha e fila", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Eva", Data(1), Data(2), new[] { new ItemSolicitado(tipo, 2) });
    l.LiberarContrato(c.Numero);
    var caminho = Path.Combine(Path.GetTempPath(), "locacao-teste-" + Guid.NewGuid() + ".json");
    try
    {
        Persistencia.Salvar(caminho, l);
        var restaurada = Persistencia.Carregar(caminho);
        Igual("N02", restaurada.ObterContrato(c.Numero).ItensLiberados.Peek());
        Igual("N03", string.Join(",", restaurada.FilaDisponibilidade(tipo)));
        restaurada.DevolverProximo(c.Numero, false, Data(2));
        Igual("N03,N02", string.Join(",", restaurada.FilaDisponibilidade(tipo)));
        Igual(2, restaurada.ProximoNumeroContrato);
    }
    finally { if (File.Exists(caminho)) File.Delete(caminho); }
});

Executar("Devolução parcial persiste e conclui posteriormente", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Fernanda", Data(1), Data(5), new[] { new ItemSolicitado(tipo, 2) });
    l.LiberarContrato(c.Numero);
    l.DevolverProximo(c.Numero, false, Data(2));
    var recuperada = Locadora.Importar(l.Exportar());
    Igual(1, recuperada.ObterContrato(c.Numero).ItensLiberados.Count);
    var final = recuperada.DevolverProximo(c.Numero, false, Data(4));
    Igual(800m, final.ValorTotal);
    Igual(true, final.ContratoConcluido);
});

Executar("Contrato não liberado não pode receber devolução", () =>
{
    var (l, tipo) = Preparar();
    var c = l.RegistrarContrato("Gabi", Data(1), Data(3), new[] { new ItemSolicitado(tipo, 1) });
    Lanca<InvalidOperationException>(() => l.DevolverProximo(c.Numero, false, Data(2)));
});

Console.WriteLine($"\nResultado: {aprovados} teste(s) aprovado(s), {falhas} falha(s).");
return falhas == 0 ? 0 : 1;

void Executar(string nome, Action acao)
{
    try { acao(); aprovados++; Console.WriteLine("[OK] " + nome); }
    catch (Exception ex) { falhas++; Console.WriteLine("[FALHOU] " + nome + ": " + ex.Message); }
}

static (Locadora, int) Preparar()
{
    var l = new Locadora();
    var tipo = l.CadastrarTipo("Notebook", 100m).Id;
    l.CadastrarEquipamento(tipo, "N01", false);
    l.CadastrarEquipamento(tipo, "N02", false);
    l.CadastrarEquipamento(tipo, "N03", false);
    return (l, tipo);
}

static DateOnly Data(int dia) => new(2026, 12, dia);
static void Igual<T>(T esperado, T obtido)
{
    if (!EqualityComparer<T>.Default.Equals(esperado, obtido))
        throw new Exception($"Esperado '{esperado}', encontrado '{obtido}'.");
}
static void Lanca<T>(Action acao) where T : Exception
{
    try { acao(); }
    catch (T) { return; }
    throw new Exception($"Era esperada uma exceção do tipo {typeof(T).Name}.");
}
