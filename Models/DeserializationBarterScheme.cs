using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace MassivesoftCore;

public record DeserializationBarterScheme : BarterScheme
{
    public DeserializationBarterScheme()
    {
        Template = Money.ROUBLES;
    }
}
