// Provides the default currency for payment entries read from item JSON.

using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;

namespace MassivesoftCore;

/// <summary>Extends SPT barter requirements with a default payment template.</summary>
public record DeserializationBarterScheme : BarterScheme
{
    /// <summary>Uses roubles when the configuration omits the payment template.</summary>
    public DeserializationBarterScheme()
    {
        Template = Money.ROUBLES;
    }
}
