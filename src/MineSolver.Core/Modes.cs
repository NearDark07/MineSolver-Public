namespace MineSolver.Core;

/// <summary>Modo escolhido pelo usuário. Todos usam o mesmo motor matemático; muda só o que se faz com o resultado.</summary>
public enum GameMode { Normal, Classic, Flags, Detonation, Taps, Treasure }

/// <summary>O que cada modo permite fazer. É a única definição dessas regras.</summary>
public static class ModeRules
{
    /// <summary>Bandeiras nunca revela casas; Detonação não revela casas seguras como estratégia.</summary>
    public static bool OpensSafeCells(this GameMode m) => m is not (GameMode.Flags or GameMode.Detonation);

    /// <summary>Só a Detonação clica em mina.</summary>
    public static bool Detonates(this GameMode m) => m == GameMode.Detonation;

    /// <summary>Toques nunca marca; Caça ao Tesouro também não, por cautela. Nos modos Normal e Clássico é opção do usuário.</summary>
    public static bool MayFlag(this GameMode m) => m is GameMode.Normal or GameMode.Classic or GameMode.Flags;

    public static bool MustFlag(this GameMode m) => m == GameMode.Flags;

    /// <summary>
    /// O quadro colorido da lateral é o que falta para vencer: bandeiras, minas a detonar ou toques.
    /// No Clássico ele é o número de minas, e no Tesouro, o de baús.
    /// </summary>
    public static bool HasObjective(this GameMode m) => m is GameMode.Flags or GameMode.Detonation or GameMode.Taps;

    public static ActionKind MainAction(this GameMode m) => m switch
    {
        GameMode.Flags => ActionKind.PlaceFlag,
        GameMode.Detonation => ActionKind.Detonate,
        _ => ActionKind.Open,
    };

    public static string Label(this GameMode m) => m switch
    {
        GameMode.Classic => Texts.ModeClassic, GameMode.Flags => Texts.ModeFlags, GameMode.Detonation => Texts.ModeDetonation,
        GameMode.Taps => Texts.ModeTaps, GameMode.Treasure => Texts.ModeTreasure, _ => Texts.ModeNormal,
    };
}
