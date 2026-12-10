using System.Text.Json;
using System.Text.Json.Serialization;

namespace Locacao.Core;

public sealed record EquipamentoPersistido(string Patrimonio, int TipoId, bool Avariado, bool EmLocacao);
public sealed record ContratoPersistido(int Numero, string Cliente, DateOnly Saida, DateOnly Retorno,
    SituacaoContrato Situacao, List<ItemSolicitado> Solicitacoes, List<string> PilhaTopoPrimeiro,
    decimal ValorDiario);

public sealed class EstadoLocadora
{
    public int ProximoTipo { get; set; } = 1;
    public int ProximoContrato { get; set; } = 1;
    public List<TipoEquipamento> Tipos { get; set; } = new();
    public List<EquipamentoPersistido> Equipamentos { get; set; } = new();
    public Dictionary<int, List<string>> Filas { get; set; } = new();
    public List<ContratoPersistido> Contratos { get; set; } = new();
}

public static class Persistencia
{
    private static readonly JsonSerializerOptions Opcoes = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static Locadora Carregar(string caminho)
    {
        if (!File.Exists(caminho)) return new Locadora();
        var json = File.ReadAllText(caminho);
        var estado = JsonSerializer.Deserialize<EstadoLocadora>(json, Opcoes)
            ?? throw new InvalidDataException("O arquivo de dados está vazio ou inválido.");
        return Locadora.Importar(estado);
    }

    public static void Salvar(string caminho, Locadora locadora)
    {
        ArgumentNullException.ThrowIfNull(locadora);
        var pasta = Path.GetDirectoryName(Path.GetFullPath(caminho))!;
        Directory.CreateDirectory(pasta);
        var temporario = caminho + ".tmp";
        File.WriteAllText(temporario, JsonSerializer.Serialize(locadora.Exportar(), Opcoes));
        File.Move(temporario, caminho, overwrite: true);
    }
}
