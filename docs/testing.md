# Testing

**English** · [Português (Brasil)](testes.md)

```powershell
dotnet test MineSolver.slnx -c Release
```

The tests do not interact with the desktop and do not need the game installed.

| Project | What it checks |
| --- | --- |
| `MineSolver.Core.Tests` | Texts in both languages; solver compared with brute force on random boards, known cases, probabilities compared with exhaustive counting, mode rules, Treasure Hunt, non-playable regions and continuity of the mine total between readings |
| `MineSolver.Vision.Tests` | Reading of synthetic screens in several sizes and scales: cells, counters, modes, victory dialog, obstructions and refusals |
| `MineSolver.Automation.Tests` | Execution in a simulated game: batches, stops, game changes, challenge objectives, continuous mode, optional guesses, probabilistic moves with limits of lives and taps, and the start key decision. Also capture freshness, with simulated frames, click delivery rules and writing and retention of files |

## Synthetic images

The images used in the tests are drawn by code in `Screen.cs`; none is a capture of the game. The symbols come from the same reference
shapes used by the reader. These tests prove grid location, tolerance to scales, the combination of color and shape and the refusals, but
they do not measure how similar the shapes are to the game.

## Tests that are not in the repository

Reading is also checked against a set of real captures, which is not distributed because it contains visual elements of the game. Those
results cannot be reproduced with this repository alone.

The graphical interface, Windows capture and click delivery have no automated coverage; they are validated by hand in the game. The
decisions taken from them are tested with simulated data.

When changing the reading, check the result in the game with **Capture and analyze (F5)**, which sends no clicks.
