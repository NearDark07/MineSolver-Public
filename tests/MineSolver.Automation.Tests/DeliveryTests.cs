using MineSolver.Automation;
using MineSolver.Core;

namespace MineSolver.Automation.Tests;

/// <summary>Um clique só é dado como entregue quando o botão foi pressionado no ponto e solto.</summary>
public class DeliveryTests
{
    [Theory]
    [InlineData(true, null, true, true, Delivery.Delivered)]
    [InlineData(true, null, true, false, Delivery.Uncertain)]   // a soltura não foi vista
    [InlineData(true, null, false, false, Delivery.Uncertain)]
    [InlineData(true, null, false, true, Delivery.Uncertain)]
    [InlineData(true, "coberto", false, true, Delivery.Discarded)]
    [InlineData(true, "coberto", false, false, Delivery.Discarded)]
    [InlineData(false, null, false, false, Delivery.Discarded)]
    public void OnlyAPressAndAReleaseMakeADelivery(bool sent, string? blocked, bool pressed, bool released, Delivery expected)
    {
        var (result, why) = DeliveryRules.Judge(sent, blocked, pressed, released);
        Assert.Equal(expected, result);
        Assert.Equal(expected == Delivery.Delivered, why is null);
        if (expected == Delivery.Uncertain) Assert.Contains("não será repetido", why);
    }

    /// <summary>O Windows desiste de um filtro lento e entrega o clique: a recusa tardia não prova que ele foi descartado.</summary>
    [Fact]
    public void ALateRefusalIsUncertain()
        => Assert.Equal(Delivery.Uncertain, DeliveryRules.Judge(true, "coberto", false, true, late: true).Result);

    /// <summary>A entrega incerta para tudo; o clique não é refeito, tenha ou não chegado ao jogo.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnUncertainClickStopsAndIsNotRepeated(bool arrived)
    {
        var seed = Enumerable.Range(0, 2000).First(s => new AutoPlayer(FakeGame.Random(s, 9, 9, 10)).Run(false, default).Moves >= 4);
        var g = FakeGame.Random(seed, 9, 9, 10);
        g.IgnoreClicks = !arrived;
        g.AfterClick = _ => throw new GameStopException(StopReason.ClickUncertain, DeliveryRules.Judge(true, null, true, false).Why!);
        var r = new AutoPlayer(g).Run(false, default);
        Assert.Equal(StopReason.ClickUncertain, r.Reason);
        Assert.Contains("não será repetido", r.Message);
        Assert.Single(g.Clicks);
        Assert.Equal(0, r.Moves);
    }
}
