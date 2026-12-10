# Projeto Locação — Estrutura de Dados 2 (CBTEDD2)

**Instituto Federal de Educação, Ciência e Tecnologia de São Paulo (IFSP) — Campus Cubatão**  
**Curso:** Tecnologia em Análise e Desenvolvimento de Sistemas  
**Disciplina:** Estrutura de Dados 2 (CBTEDD2)  
**Trabalho:** 12 — Projeto Locação (Final), semanas 18–19, 2026

Aplicação de console em **C# / .NET 8** para cadastro de equipamentos, contratos de locação, retirada e devolução com **fila (FIFO)** e **pilha (LIFO)**. Inclui persistência local em JSON, diagrama UML e testes automatizados sem dependências externas.

## Requisitos

- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0) ou superior compatível com o alvo `net8.0`.
- Windows, Linux ou macOS. Visual Studio 2022 (com suporte a .NET 8), Visual Studio Code ou terminal.

## Executar

Na pasta raiz do repositório:

```bash
dotnet run --project src/Locacao.Console
```

Testes:

```bash
dotnet run --project tests/Locacao.Tests
```

Compilar:

```bash
dotnet build ProjetoLocacao.sln
```

**Visual Studio:** abra `ProjetoLocacao.sln`, marque `Locacao.Console` como projeto de inicialização e pressione F5 ou Ctrl+F5.

## Menu — oito funcionalidades do enunciado

| Opção | Função |
| --- | --- |
| 1 | Cadastrar tipo de equipamento, com descrição e diária |
| 2 | Consultar tipos e patrimônios, incluindo disponibilidade e avarias |
| 3 | Cadastrar patrimônio vinculado a um tipo |
| 4 | Registrar contrato sequencial, cliente, datas, tipos e quantidades |
| 5 | Consultar contratos e itens solicitados |
| 6 | Liberar contrato: retirar patrimônios das filas e empilhar |
| 7 | Consultar contratos liberados e pilha de itens pendentes |
| 8 | Devolver patrimônios da pilha, marcar avarias e fechar contrato |

Existe também a opção `0` para sair.

## Regras de negócio

1. **Tipos:** descrição obrigatória, diária positiva e ID sequencial.
2. **Patrimônio:** identificador único em toda a empresa; item inicialmente avariado não entra na fila de disponibilidade.
3. **Contrato:** número sequencial, cliente, saída e retorno previsto, um ou mais tipos de equipamentos com quantidades positivas. O retorno previsto não pode anteceder a saída.
4. **Fila FIFO por tipo:** a primeira unidade disponível é a primeira liberada. A unidade que volta sem avaria retorna **ao fim da fila**.
5. **Liberação:** valida a disponibilidade total de todos os tipos *antes* de retirar qualquer unidade. Se não houver estoque suficiente, não libera parcialmente.
6. **Pilha LIFO por contrato:** a devolução deve ocorrer em ordem inversa à retirada dos patrimônios: o último a sair é o primeiro a voltar.
7. **Avaria:** a cada devolução, o operador responde se o patrimônio voltou avariado. Se sim, o item fica fora da fila e não pode ser alugado novamente.
8. **Encerramento:** quando a última unidade é devolvida, o programa exibe o valor devido e remove o contrato da lista de contratos ativos.
9. **Datas e cobrança:** diária calculada **de forma inclusiva**, da data agendada de saída até a data efetiva informada na conclusão. Exemplo: saída dia 1, devolução dia 3 = três diárias. Retorno antecipado cobra menos dias; atraso cobra mais dias. O valor diário do contrato fica fixado no registro. Não há multa adicional, pois o enunciado não a exige.
10. **Disponibilidade de estoque:** contratos pendentes não reservam equipamentos. A conferência ocorre na liberação. Não há verificação de conflitos futuros entre agendas, pois o enunciado pede controle de liberação e devolução efetivas, não um sistema de reservas por calendário.
11. **Devolução parcial:** é possível interromper a devolução e retomá-la pela opção 8; ao concluir, a cobrança usa a data da última devolução. A informação dos itens anteriores é mantida em JSON.
12. **Dados locais:** o sistema salva automaticamente em `dados/locacoes.json` na pasta de execução. Esse diretório está no `.gitignore` para não expor cadastros em repositórios públicos.

## Exemplo completo para demonstração

1. Opção **1**: cadastrar tipo `Notebook`, com diária de `100,00`.
2. Opção **3**: cadastrar patrimônios `N01`, `N02` e `N03` para esse tipo, todos sem avaria.
3. Opção **4**: cadastrar cliente `Empresa ABC`, saída `01/12/2026`, retorno previsto `03/12/2026`, tipo Notebook, quantidade 2. Previsão de cobrança: **R$ 600,00**.
4. Opção **6**: liberar o contrato. A fila passa de `[N01, N02, N03]` para `[N03]`. A pilha recebe `[N01, N02]`, com `N02` no topo.
5. Opção **7**: consultar a ordem de devolução: primeiro `N02`, depois `N01`.
6. Opção **8**: informar devolução em `03/12/2026`. Devolver `N02` sem avaria, depois `N01` sem avaria. A fila passa a `[N03, N02, N01]`.
7. O fechamento mostra **3 diárias × 2 equipamentos × R$ 100,00 = R$ 600,00**. O contrato deixa de aparecer nas consultas.

**Cenário de avaria:** se `N02` voltar avariado, a fila final será `[N03, N01]`; `N02` continuará cadastrado, com situação `AVARIADO`.

## Organização do código

```text
Projeto-Locacao-Final/
├── ProjetoLocacao.sln
├── README.md
├── .gitignore
├── src/
│   ├── Locacao.Core/
│   │   ├── Entidades.cs       # Modelos do domínio
│   │   ├── Locadora.cs        # Regras de negócio, filas e pilhas
│   │   └── Persistencia.cs    # Serialização de estados em JSON
│   └── Locacao.Console/
│       └── Program.cs         # Menu e leitura de dados do operador
├── tests/
│   └── Locacao.Tests/
│       └── Program.cs         # Testes automatizados sem NuGet
└── docs/
    ├── diagrama-classes.md
    ├── diagrama-classes.puml
    └── diagrama-classes.png
```

## Diagrama de classes

![Diagrama de classes](docs/diagrama-classes.png)

O arquivo [`docs/diagrama-classes.md`](docs/diagrama-classes.md) contém o código Mermaid; o arquivo [`docs/diagrama-classes.puml`](docs/diagrama-classes.puml) contém a versão PlantUML.

## Como publicar no GitHub

Na pasta raiz do projeto, após criar um repositório vazio na sua conta:

```bash
git init
git add .
git commit -m "feat: projeto final de locacao com fila e pilha"
git branch -M main
git remote add origin https://github.com/SEU-USUARIO/NOME-DO-REPOSITORIO.git
git push -u origin main
```

Também é possível enviar todos os arquivos pelo menu **Add file → Upload files** do GitHub depois de extrair o ZIP.

## Observações acadêmicas

O projeto representa uma implementação de referência para o enunciado disponibilizado. As regras de cálculo de diárias e a ausência de reservas futuras estão declaradas explicitamente acima porque o enunciado não as especifica. A demonstração deve evidenciar o uso de `Queue<T>` e `Stack<T>` e a retirada de contratos após a devolução completa.
