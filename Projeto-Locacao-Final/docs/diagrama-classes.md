# Diagrama de classes

O diagrama também está em `diagrama-classes.puml` (PlantUML) e em `diagrama-classes.png`.

```mermaid
classDiagram
    class Locadora {
      -Dictionary~int, TipoEquipamento~ tipos
      -Dictionary~string, Equipamento~ equipamentos
      -Dictionary~int, Queue~string~~ filas
      -Dictionary~int, ContratoLocacao~ contratos
      +CadastrarTipo()
      +CadastrarEquipamento()
      +RegistrarContrato()
      +LiberarContrato()
      +DevolverProximo()
      +Exportar()
      +Importar()
    }
    class TipoEquipamento {
      +int Id
      +string Descricao
      +decimal ValorDiaria
    }
    class Equipamento {
      +string Patrimonio
      +int TipoId
      +bool Avariado
      +bool EmLocacao
    }
    class ItemSolicitado {
      +int TipoId
      +int Quantidade
    }
    class ContratoLocacao {
      +int Numero
      +string Cliente
      +DateOnly DataSaida
      +DateOnly DataRetornoPrevisto
      +SituacaoContrato Situacao
      +List~ItemSolicitado~ Solicitacoes
      +Stack~string~ ItensLiberados
    }
    class Persistencia {
      +Carregar()
      +Salvar()
    }
    Locadora "1" o-- "0..*" TipoEquipamento : administra
    TipoEquipamento "1" --> "0..*" Equipamento : possui
    Locadora "1" o-- "0..*" ContratoLocacao : controla
    ContratoLocacao "1" *-- "1..*" ItemSolicitado : solicita
    ItemSolicitado "0..*" --> "1" TipoEquipamento : referencia
    ContratoLocacao ..> Equipamento : libera/devolve
    Persistencia ..> Locadora : serializa
```

## Estruturas de dados

- `Dictionary<int, Queue<string>>`: uma fila de patrimônios disponíveis para cada tipo, em ordem FIFO.
- `Stack<string>`: uma pilha de patrimônios ainda pendentes de devolução em cada contrato liberado, em ordem LIFO.
- `Dictionary<int, ContratoLocacao>` e `Dictionary<int, TipoEquipamento>`: acesso por identificação.
- `List<ItemSolicitado>`: tipos e quantidades solicitados por contrato.

**Exemplo:** se os itens A, B e C são liberados nessa ordem, a pilha será devolvida na ordem C, B, A. Se voltarem sem avaria, cada item retorna ao fim da sua fila de disponibilidade.
