# Blame the Ref (working title)

A roguelike about being a football referee. Godot 4 (.NET) and C#.

This is **Test A**: one match, to find out whether it is fun, now drawn in the style from `docs/ART_DIRECTION.md`.

## Play it

Open `Game/project.godot` in Godot 4.8 (.NET edition, with the .NET 10 SDK installed) and press F5.

You see each incident once, from where the referee stands. Click whoever is to blame, and pick a card. The Laws of the Game decide what was right: press L for the short version. Every option shows what it does to Authority and Heat before you choose. At corners and free kicks, click where to stand, then where to look (right-click goes back). Before the kick, click two players who are at it for a quiet word. At free kicks, choose who minds the wall.

Space moves on, Tab opens sliders for the drawing and shows the speed, F10 swaps a sharper picture for a faster one, F11 is full screen.

## What is where

- `Rules/`: every rule, in plain C#. All the numbers are in `Rules/Data/` and can be changed without touching code.
- `Rules.Tests/`: tests for the rules. Run `dotnet test Rules.Tests`.
- `Sim/`: bots that play thousands of matches. Run `dotnet run -c Release --project Sim 5000`.
- `Game/`: the Godot project. It shows the match and contains no rules.
- `docs/GAME_DESIGN.md`: rules, numbers and what to build first. Section 14 has the numbers in use now.
- `docs/ART_DIRECTION.md`: the look, and how to test it.
- `docs/PROMPTS.md`: the two starting prompts for Claude Code.
- `docs/reference/`: target pictures.
