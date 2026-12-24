using Ledger.Accounts;

namespace Ledger;

internal static class Messages
{
    public static string Of(PayResult result)
    {
        switch (result)
        {
            case PayResult.NoSuchAccount:
                return "no such account";
            case PayResult.InvalidAmount:
                return "not an amount";
            case PayResult.NotEnough:
                return "not enough money";
            default:
                return "paid";
        }
    }
}
