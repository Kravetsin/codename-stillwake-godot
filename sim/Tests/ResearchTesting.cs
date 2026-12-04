namespace Stillwake.Sim.Tests;

/// <summary>The market's purchases in a test: what reaches the crew as their pieces would (2026-11-08-mafia-deliveries).</summary>
internal static class ResearchTesting
{
    /// <summary>
    /// Every delivery in flight received at once, as its piece caught or broken would: an upgrade or blueprint granted, gear into
    /// hero 0's hands; the container's loot is left to <c>DeliveriesTests</c>.
    /// </summary>
    public static void Receive(Scenario w)
    {
        foreach (var delivery in w.M.Knowledge.Deliveries.ToList())
        {
            w.M.Knowledge.Delivered(delivery.Id);
            if (Content.Research.GearSold.Contains(delivery.Good, StringComparer.Ordinal)) w.GiveItems(0, (delivery.Good, 1));
            else if (delivery.Good != Content.Research.Confiscated) w.M.Knowledge.Grant(delivery.Good);
        }
    }

    /// <summary>Lot <paramref name="id"/>'s credits earned and its resources given to hero <paramref name="peer"/>: what buying it takes.</summary>
    public static Scenario Afford(this Scenario w, string id, int peer = 0)
    {
        var lot = Content.Research.Node(id)!;
        w.M.Knowledge.Earn(Research.Prices.Of(lot));
        if (lot.Pay.Count > 0) w.GiveItems(peer, [.. lot.Pay]);
        return w;
    }
}
