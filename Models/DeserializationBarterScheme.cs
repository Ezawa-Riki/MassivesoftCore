using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using System.Text.Json.Serialization;

namespace MassivesoftCore;

public record DeserializationBarterScheme : BarterScheme
{
    private static readonly MongoId DefaultTemplate = Money.ROUBLES;

    [JsonPropertyName("_tpl")]
    public override MongoId Template
    {
        get => base.Template;
        set => base.Template = value;
    }

    public DeserializationBarterScheme()
    {

        if (base.Template == default(MongoId))
        {
            base.Template = DefaultTemplate;
        }
    }
}
