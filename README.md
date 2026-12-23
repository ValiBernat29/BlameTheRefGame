# Blame the Ref (working title)

A roguelike about being a football referee. Godot 4 (.NET) and C#.

This is **Test A**: one match, in plain shapes, to find out whether it is fun.

## Play it

Open `Game/project.godot` in Godot 4.8 (.NET edition, with the .NET 10 SDK installed) and press F5.

## The art test

`ArtTest/` is one corner in the game's own drawn style, played on the pitch. Open `ArtTest/project.godot` the same way.
Tab opens sliders for Heat and for every part of the drawing. B shows the Big Call look, F11 is full screen.
Unlike the real match, it lets you see what really happened after each call.

## What is where

- `Rules/`: every rule, in plain C#. All the numbers are in `Rules/Data/` and can be changed without touching code.
- `Rules.Tests/`: tests for the rules. Run `dotnet test Rules.Tests`.
- `Sim/`: four bots that play thousands of matches. Run `dotnet run -c Release --project Sim 5000`.
- `Game/`: the Godot project. It shows the match and contains no rules.
- `ArtTest/`: the art test. It uses the same rules as the game.
- `docs/GAME_DESIGN.md`: rules, numbers and what to build first. Section 14 has the numbers in use now.
- `docs/ART_DIRECTION.md`: the look, and how to test it.
- `docs/PROMPTS.md`: the two starting prompts for Claude Code.
- `docs/reference/`: target pictures.
