using MineSolver.Core;

namespace MineSolver.Automation.Tests;

/// <summary>Modo automático, tabuleiro novo, primeira jogada e modo contínuo.</summary>
public class FinishingTests
{
    /// <summary>Semente cuja partida o solver vence inteira sem adivinhar, também depois de recomeçar.</summary>
    private static FakeGame Winnable()
    {
        for (var seed = 1; ; seed++)
        {
            var g = FakeGame.Random(seed, 9, 9, 6);
            var p = new AutoPlayer(g);
            if (p.Run(false, default).Reason != StopReason.Won) continue;
            var again = FakeGame.Random(seed, 9, 9, 6);
            again.Restart();
            if (new AutoPlayer(again) { OpenFirst = true, Pick = n => n / 2 }.Run(false, default).Reason == StopReason.Won) return FakeGame.Random(seed, 9, 9, 6);
        }
    }

    private static AutoPlayer Continuous(FakeGame g) => new(g) { Continuous = true, OpenFirst = true, Pick = n => n / 2, ScreenLimit = TimeSpan.FromMilliseconds(300) };

    [Fact]
    public void AutomaticModeUsesWhatTheScreenShows()
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Recognised = GameMode.Taps;
        var p = new AutoPlayer(g) { AutoMode = true, PlaceFlags = true };
        p.Run(false, default);
        Assert.Equal(GameMode.Taps, p.Mode);
        Assert.NotEmpty(g.Clicks);
        Assert.DoesNotContain(g.Clicks, c => c.Press == Press.Right); // Toques nunca marca
    }

    [Fact]
    public void AnInconclusiveScreenWaitsForTheUser()
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        var r = new AutoPlayer(g) { AutoMode = true, OpenFirst = true, Continuous = true }.Run(false, default);
        Assert.Equal(StopReason.UnknownMode, r.Reason);
        Assert.Contains("Escolha o modo", r.Message);
        Assert.Empty(g.Clicks);
        Assert.Equal(0, g.Presses);
    }

    [Fact]
    public void AManualChoiceThatTheScreenDisprovesIsRefused()
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Recognised = GameMode.Classic;
        var r = new AutoPlayer(g) { Mode = GameMode.Flags }.Run(false, default);
        Assert.Equal(StopReason.WrongMode, r.Reason);
        Assert.Empty(g.Clicks);
    }

    [Fact]
    public void ANewBoardDiscardsThePreviousGameAndItsMode()
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Recognised = GameMode.Normal;
        var p = new AutoPlayer(g) { AutoMode = true };
        var notes = new List<string>();
        p.Noted += notes.Add;
        p.Run(true, default);
        Assert.Equal(GameMode.Normal, p.Mode);
        g.Restart();
        g.Open(0);
        g.Recognised = null; // tabuleiro novo sem provas: o modo anterior não pode valer para ele
        var clicks = g.Clicks.Count;
        var r = p.Run(false, default);
        Assert.Equal(StopReason.UnknownMode, r.Reason);
        Assert.Equal(clicks, g.Clicks.Count);
        Assert.Contains(notes, n => n.StartsWith("tabuleiro novo"));
        g.Recognised = GameMode.Taps;
        p.Run(true, default);
        Assert.Equal(GameMode.Taps, p.Mode);
    }

    [Fact]
    public void WithoutTheOptionAClosedBoardIsLeftToTheUser()
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Restart();
        var r = new AutoPlayer(g).Run(false, default);
        Assert.Equal(StopReason.NoGuaranteedMoves, r.Reason);
        Assert.Contains("Fazer a primeira jogada", r.Message);
        Assert.Empty(g.Clicks);
    }

    [Theory]
    [InlineData(GameMode.Normal, true)]
    [InlineData(GameMode.Classic, true)]
    [InlineData(GameMode.Taps, true)]
    [InlineData(GameMode.Flags, false)]
    [InlineData(GameMode.Detonation, false)]
    public void TheFirstCellIsOpenedOnlyWhereTheModeOpensCells(GameMode mode, bool opens)
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Restart();
        var moves = new List<MoveDone>();
        var p = new AutoPlayer(g) { Mode = mode, OpenFirst = true, Pick = _ => 0 };
        p.Moved += moves.Add;
        p.Run(true, default);
        Assert.Equal(opens ? 1 : 0, g.Clicks.Count);
        if (!opens) return;
        Assert.Equal((0, Press.Left), g.Clicks[0]);
        Assert.True(Assert.Single(moves).Opening);
    }

    [Fact]
    public void ATreasureFirstCellNeedsTwoHearts()
    {
        var g = FakeGame.Random(3, 9, 9, 10);
        g.Restart();
        (g.Lives, g.Objective) = (1, 1);
        new AutoPlayer(g) { Mode = GameMode.Treasure, OpenFirst = true }.Run(false, default);
        Assert.Empty(g.Clicks);
    }

    [Fact]
    public void ContinuousModeStartsAnotherGameAfterEachWin()
    {
        var g = Winnable();
        g.OffersNewGame = true;
        var p = Continuous(g);
        // Depois da terceira vitória o diálogo deixa de aparecer: termina por prazo, sem clicar em nada.
        g.AfterClick = game => { if (game.Games == 3) game.OffersNewGame = false; };
        var r = p.Run(false, default);
        Assert.Equal(StopReason.NoNewGame, r.Reason);
        Assert.Equal(2, g.Presses);
        Assert.Equal(0, g.BadPresses);
        Assert.Equal(3, r.Stats.Won);
        Assert.Equal(g.Clicks.Count, r.Moves);
        Assert.Contains("Partidas vencidas nesta execução: 3", r.Message);
    }

    [Fact]
    public void AnAdvertisementIsWaitedOutAndNeverClicked()
    {
        var g = Winnable();
        g.OffersNewGame = true;
        (g.AdBefore, g.AdAfter) = (5, 4);
        var p = Continuous(g);
        g.AfterClick = game => { if (game.Games == 2) game.OffersNewGame = false; };
        var r = p.Run(false, default);
        Assert.Equal(1, g.Presses);
        Assert.Equal(0, g.BadPresses);
        Assert.Equal(2, r.Stats.Won);
    }

    [Fact]
    public void AScreenThatStaysUnknownPausesWithoutAnyClick()
    {
        var g = Winnable();
        g.OffersNewGame = true;
        g.AdBefore = int.MaxValue;
        var r = Continuous(g).Run(false, default);
        Assert.Equal(StopReason.NoNewGame, r.Reason);
        Assert.Contains("Nada foi clicado", r.Message);
        Assert.Equal(0, g.Presses);
    }

    /// <summary>“Continuar” depois da pausa retoma a espera; se o usuário já abriu a partida, joga a que está na tela.</summary>
    [Fact]
    public void ContinuingAfterThePauseResumes()
    {
        var g = Winnable();
        g.OffersNewGame = true;
        g.AdBefore = int.MaxValue;
        var p = Continuous(g);
        Assert.Equal(StopReason.NoNewGame, p.Run(false, default).Reason);
        g.AdBefore = 0;
        g.AfterClick = game => { if (game.Games == 2) game.OffersNewGame = false; };
        var r = p.Run(false, default);
        Assert.Equal(1, g.Presses);
        Assert.Equal(1, r.Stats.Won);
    }

    /// <summary>O último toque foi do usuário e, ao continuar, já havia o diálogo de vitória.</summary>
    [Fact]
    public void AGameFinishedByTheUserIsAlsoFollowedByANewOne()
    {
        var g = Winnable();
        var p = Continuous(g);
        p.OpenFirst = true;
        Assert.Equal(StopReason.StepDone, p.Run(true, default).Reason);
        for (var i = 0; i < g.State.Length; i++) if (!g.Mines[i]) g.State[i] = Content.Open; // o usuário terminou
        g.OffersNewGame = true;
        g.AfterClick = game => { if (game.Games == 2) game.OffersNewGame = false; };
        var r = p.Run(false, default);
        Assert.Equal(1, g.Presses);
        Assert.Equal(0, g.BadPresses);
        Assert.Equal(2, r.Stats.Won);
    }

    [Fact]
    public void StopDuringTheWaitSendsNothing()
    {
        var g = Winnable();
        g.OffersNewGame = true;
        using var cts = new CancellationTokenSource();
        var p = Continuous(g);
        p.Progress += m => { if (m.StartsWith("Modo contínuo")) cts.Cancel(); };
        var r = p.Run(false, cts.Token);
        Assert.Equal(StopReason.User, r.Reason);
        Assert.Equal(0, g.Presses);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void SingleStepsAndTheUncheckedOptionNeverAskForANewGame(bool continuous, bool single)
    {
        var g = Winnable();
        g.OffersNewGame = true;
        var p = new AutoPlayer(g) { Continuous = continuous };
        for (var i = 0; i < 200 && p.Run(single, default).Reason == StopReason.StepDone; i++) { }
        Assert.Equal(0, g.Looks);
        Assert.Equal(0, g.Presses);
    }

    [Fact]
    public void AWonChallengeIsNotRepeated()
    {
        var g = Winnable();
        g.OffersNewGame = true;
        var r = new AutoPlayer(g) { Mode = GameMode.Classic, Continuous = true }.Run(false, default);
        Assert.Equal(StopReason.Won, r.Reason);
        Assert.Contains("desafio diário", r.Message);
        Assert.Equal(0, g.Looks);
    }
}
