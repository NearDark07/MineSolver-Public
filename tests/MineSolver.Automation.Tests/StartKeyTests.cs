using MineSolver.Automation;

namespace MineSolver.Automation.Tests;

public class StartKeyTests
{
    [Theory]
    [InlineData(true, false, false, StartAction.Start)]
    [InlineData(true, false, true, StartAction.Continue)]
    [InlineData(true, true, false, StartAction.Ignore)] // já em andamento: nada de duas execuções
    [InlineData(true, true, true, StartAction.Ignore)]
    [InlineData(false, false, false, StartAction.Ignore)] // outro aplicativo na frente
    [InlineData(false, false, true, StartAction.Ignore)]
    public void F1OnlyActsOnTheGameAndNeverTwice(bool gameInFront, bool busy, bool paused, StartAction expected)
        => Assert.Equal(expected, StartKey.Decide(gameInFront, busy, paused));
}
