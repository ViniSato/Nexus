using System.Text.Json.Serialization;

namespace Nexos.Application.FinancialPlanning;

/// <summary>Classificação financeira: titular nulo identifica um lançamento compartilhado.</summary>
public abstract record ClassifiedFinancialRequest
{
    public Guid? CategoryId { get; init; }

    public Guid? OwnerUserId
    {
        get;
        init { field = value; HasOwnerUserId = true; }
    }

    [JsonIgnore]
    public bool HasOwnerUserId { get; private set; }
}
