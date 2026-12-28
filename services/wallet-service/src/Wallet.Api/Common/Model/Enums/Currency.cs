using System.Text.Json.Serialization;

namespace Wallet.Api.Common.Model.Enums;
[JsonConverter(typeof(JsonStringEnumConverter<CurrencyISOCode>))]
public enum CurrencyISOCode
{
    USD,
    NGN
}