# Architecture

**English** · [Português (Brasil)](arquitetura.md)

MineSolver is written in C# for .NET 10 and split into four projects. Dependencies follow a single direction: the interface knows the
automation, which knows the reading and the mathematical engine; the engine knows none of the others.

| Project | Responsibility | External dependencies |
| --- | --- | --- |
| `MineSolver.Core` | Board rules, solver, rules of each mode and interface texts | none |
| `MineSolver.Vision` | From image to visual board | OpenCvSharp |
| `MineSolver.Automation` | Planning, execution and checking of moves | none |
| `MineSolver.App` | WPF interface, window capture and click delivery | Windows APIs |

## Execution cycle

1. **Capture** the game window.
2. **Recognize** the board, the counters and the mode.
3. **Solve** and gather every guaranteed move in a batch.
4. **Execute** the batch, one click at a time. The next click is only sent after the previous cell reacts on screen.
5. **Check** the result with a full reading, which is the basis for the next analysis.

The conclusions of an analysis remain valid while only its own moves change the board. Any unexpected change discards the rest of the
batch.

With probabilistic moves allowed and no useful guaranteed move, the batch is replaced by a single move, and the cycle starts again.

## Capture

The window is located by the identity of the game's Microsoft Store package; window titles are not queried. The image comes from
`Windows.Graphics.Capture`, restricted to that window; there is no code for monitor capture. Windows interfaces are called directly
(`ComRef`, `GraphicsDevice`), without Windows SDK components.

Windows only sends frames when the window changes, and drops frames while nobody reads them. So the absence of a new frame does not
prove the screen is the same. `LiveView` accepts an image as current only if it was composed at most 100 ms ago and the queue did not
fill up, if it arrived after the queue was empty, or if it is the first of a freshly opened capture session. A still window is confirmed
by that new session; an interrupted capture does not confirm it, and the run stops after a limited wait.

## Reading

- **Grid.** `GridLocator` finds the cell faces by color and fits the mesh by least squares, without knowing the number of rows and
  columns beforehand. Boards that may be cut off are refused.
- **Cells.** `CellClassifier` combines background, color and shape. If the evidence disagrees, the cell is left unrecognized and never
  receives a move.
- **Counters.** `CounterReader` reads the mine counter and, in challenges, the colored objective box.
- **Mode.** `ModeReader` requires the drawing in the middle of the board and the color of the side box to agree. A Normal game is the one
  that has neither and whose counter was read.
- **Victory dialog.** `DialogReader` requires the panel, the title and the new game button in the expected positions, in Portuguese or
  English.

The reference shapes are original drawings, described in code by lines, arcs and polygons (`Templates` and `Sketch`), with parameters
adjusted to match the look of the game. The project includes no images from the game.

## Mathematical engine

The solver treats each number as a constraint on the neighboring cells and applies, in this order:

1. direct rules on each number;
2. comparison between sets of cells;
3. counting of every compatible configuration in each independent region;
4. the total number of mines of the game, when it is reliable.

The game counter subtracts flags and detonated mines and may lag. With marks on the board, the total seen before them
(`StartingCount`) only holds in two cases: the reading is the check of our own moves, or the sum shown on screen gives the same total and
already revealed numbers repeat. Having the same size, or no contradiction, is not enough. The same rule applies to the number of chests,
and the mode is recognized again at each command.

In Normal and Flags modes, a game may be read for the first time already with flags. In that case the sum shown on screen is used, after
two identical readings. A counter lagging longer than that interval would still give a wrong total.

A cell is only classified as safe or mine if the conclusion holds in every configuration. If the numbers are incompatible with each
other, no conclusion is presented. Regions that exceed the calculation limit are reported as incomplete.

### Probabilities

`Solver.Estimate` (`Probability.cs`) is separate from the guaranteed engine and never changes its conclusions. It runs only when
probabilistic moves are allowed and no guaranteed move is useful. Using the same independent regions, it counts in how many configurations
each cell has a mine and combines the regions with the mine total and with the cells that touch no number.

Without a reliable total, the density of mines is deduced from the numbers in view, and the result is an estimate. Counting is limited to
one second; a region that exceeds the limit receives no move, and the others are estimated in the same way. Between equal chances, the
cell most likely to open the board or to inform about its neighbors is preferred.

## Modes

The engine is the same in every mode; the allowed actions change, defined in `ModeRules`.

| Mode | Actions |
| --- | --- |
| Normal and Classic | Opens safe cells; flagging mines is optional |
| Flags | Flags proven mines; opens no cells |
| Detonation | Clicks proven mines only |
| Taps | Opens safe cells; does not flag mines |
| Treasure Hunt | Opens safe cells and the proven chest; does not flag mines |

The regions without playable cells, present in challenges, contain no mines and are never clicked. In Treasure Hunt, `TreasureFinder`
uses the rule that the chest is away from the border and has every neighbor mined. The optional guesses of this mode are separate moves
and are never part of a batch.

Probabilistic moves are also separate, and follow the goal of each mode:

| Mode | Probabilistic move |
| --- | --- |
| Normal | Opens the cell least likely to be a mine |
| Classic, Taps and Treasure Hunt | The same, only when two or more lives are read |
| Flags | Flags the most likely mine, taking the flags already placed as correct |
| Detonation | While taps exceed the mines left to detonate, opens a proven safe cell that informs about undetermined neighbors; otherwise, detonates the most likely mine. With no spare tap, only proven ones |

The application options are independent of the recognized mode, which still decides which actions are valid.

## Execution safeguards

- `Clicker` is the only component that sends clicks. Before each one, it checks the identity, position, size, scale and focus of the game
  window, that no other window is over the cell and, on an image proven current, that the cell is still the same and the board was not
  covered.
- `MouseGuard` observes the mouse during the run. The user's events are not blocked; only a click of the application itself can be
  discarded, if conditions change at the moment of sending. A click is only considered delivered when the button was pressed at the point
  and released. Without that confirmation the run stops, and the button is released if it still appears pressed and the user pressed no
  button in the meantime.
- F8 and F2 are registered globally during the run (`HotKeys`), on their own thread. If F8 cannot be registered, automation does not start;
  F2 is an additional key.
- F1 is registered only while the game window is in the foreground. `StartKey` decides whether it starts, continues or does nothing;
  holding the key does not repeat it, and a run already in progress is not duplicated.
- A click with no effect on a cell is not repeated, and only one automation can be active at a time. "New Game" may receive another click
  if a screen covers the dialog and it reappears, with at most three clicks in total.

The command `MineSolver.exe --verificar result.txt` tests the F8, F2 and F1 keys, the mouse observation, single-instance execution and game
detection, without opening a window, moving the mouse or clicking. The checks made at each click are not part of that test.

## Files

`ManagedFiles` writes the captures and the logs. The result only reports success after the files are complete. Retention deletes only
files whose name and contents are the application's (for captures, the text keeps the SHA-256 digest of the image), never in subfolders,
and does not act on folders or files that are redirections.

## Languages

The texts shown to the user are in `MineSolver.Core/Localization`, with the languages side by side; a new language is one more parameter
of the same method, and the compiler points out what is missing. Reading of the board, counters and mode uses only color, shape and
position, so it does not depend on the game's language. The exception is the victory dialog, which also checks the title and the button.

## Diagnostics

`MineSolver.exe --render image.png output.png` writes the interface to a file, without opening a window, and writes a summary of the
analysis to `output.txt`. If the first argument is `jogo`, the image is a capture of the game window, without clicks. On failure, the
reason is in `output.erro.txt`. Existing files with those names are replaced.

| Optional environment variable | Values |
| --- | --- |
| `MINESOLVER_TEMA` | `escuro` (dark) |
| `MINESOLVER_IDIOMA` | `pt-BR` or `en-US`; applies only to the generated image |
| `MINESOLVER_LAYOUT` | `painel` (narrow window) or `real` (real board only) |
| `MINESOLVER_ALTURA` | Height in pixels, used with the `painel` layout |
| `MINESOLVER_MODO` | `Normal`, `Classic`, `Flags`, `Detonation`, `Taps` or `Treasure` |
