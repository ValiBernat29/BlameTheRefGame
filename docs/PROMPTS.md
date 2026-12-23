# Prompts for Claude Code

Use a separate session for each test. Test A and Test B can be done in either order.

## Test A: is one match fun?

```
Read docs/GAME_DESIGN.md in full. We are building Test A from section 11 and nothing beyond it.

Before writing any code:
1. List the open questions in section 13 that block Test A. Propose a starting value or rule for each, in one table, including the Authority and Heat effect of every decision for tackles, dives and shirt pulls. Wait for my approval.
2. Then give me a short build plan in small steps, each ending in something I can run.

Rules for the work:
- The Rules library is plain C# with no Godot references. The Godot project contains no game rules.
- One seeded random generator. The same seed and the same choices must replay the same match.
- Tools, teams and incidents are data, not hard-coded.
- What the referee can see is calculated in the Rules library.
- Authority and Heat must never reveal whether a call was correct. Write a test for that.
- Plain shapes only. Do not work on art.
- Start with rules and tests, then the simulator, then Godot.

After the simulator works, run the four bots for several thousand matches each and show me the results. I especially want to know whether booking everyone is a winning strategy for Brenda.

Once we agree on each step's result, commit it. If the design doc turns out to be wrong or unclear, tell me and suggest an edit instead of working around it.
```

## Test B: can it look like this, moving?

```
Read docs/ART_DIRECTION.md in full and look at the three pictures in docs/reference. We are building Test B from that document and nothing beyond it.

This is an experiment. Put it in its own Godot 4 .NET project in ArtTest/, separate from the game. The code can be thrown away; what we learn can't.

Before writing any code, check the current Godot documentation for the version I have installed and tell me which rendering approach you suggest for the pen outline and hatching, with one alternative and why you'd pick the first.

Then build in this order, stopping after each step so I can look at it:
1. The swirling pitch with a Heat slider.
2. The view cone and blind spots, with a slider that moves the referee.
3. Placeholder players in a looping tackle, with seen and dotted states.
4. Pen outlines and the pale edge, redrawn 8 to 12 times a second.
5. Hatching, then paper texture and colour slipping outside the lines.
6. The impact: short freeze, burst of strokes, chalk ghosts.

Make every visual setting adjustable while it runs. Show the frame rate on screen. After each step, tell me what looks worse than the reference pictures and what it costs in performance.

At the end, compare the result with the pass marks in ART_DIRECTION.md and add a short "What we learned" section to that file.
```
