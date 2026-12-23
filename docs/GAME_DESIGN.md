# Blame the Ref (working title)

A roguelike about being a football referee. You climb from park pitches to the biggest final in the world, one match at a time, while someone is fixing results.

**Engine:** Godot 4 (.NET edition) with C#. **Platform:** PC. **View:** 2D.

> **How to read this document**
> Everything here can change. Items marked **[start]** are first-guess numbers to be tuned by simulation and playtesting. Items marked **[open]** are undecided: ask before building them. Section 11 defines what to build first. Do not build beyond it.

## 1. Design pillars

1. **You can always make the right call, but you can't always afford it comfortably.** The laws are never locked behind a card or a resource.
2. **The right call and the easy call are often different.** If the right call is always the best move, this is only a spotting game.
3. **What you see depends on where you stood.** A miss should feel like "I should have stood there", never like bad luck.
4. **How you referee shapes the run.** Results decide the path.
5. **Every run is different, but the ingredients become familiar.** Skill carries over, answers don't.

## 2. Resources

| Resource | Lasts | Purpose |
|---|---|---|
| **Authority** | Whole run | Health, and whether they listen. 0 means the match is abandoned |
| **Heat** | One match | Anger of players and fans, 0 to 100. Makes incidents nastier and leaves less time to decide |
| **Nerve** | One match | Composure. Pays for tools, a second look and a quiet word before a kick |
| **Legs** | One match | Stamina, spent to reach better positions before a kick |
| **Accuracy** | One match, hidden | Share of correct decisions, revealed at full time |
| **Strikes** | Whole run | Licence. Start with 3; at 0 the run is lost |

**Values [start]**
- Authority: starts at 60 of 100, set per referee, so there is room to climb.
- Heat: starting value set by the fixture. At 100 a flashpoint happens (it all kicks off on the pitch): Authority -15, Heat returns to 50.
- Nerve: start 5, maximum 10. After each incident gain 1, or 2 if no tools were used.
- What each level does is in section 14, "What the resources do".

**Calls are a trade.** The crowd is at home. A call against the away side wins Authority and cools the match, one against the home side does the opposite, and a card buys Authority with Heat. Every incident offers a way up and a way down, and the truth is a third pull that agrees with neither.

**Important rule: no leaks.** Authority and Heat react to how *popular* a call is, not to whether it was correct. Correctness stays hidden until full time, unless an effect explicitly plays the replay (Big Calls, *Make an example*).

## 3. A match (about 5 minutes)

1. **Team sheets:** two or three scouting notes. Choose one thing to prepare for: set pieces, a troublemaker or the crowd.
2. **First half:** two small incidents and two big moments.
3. **Half-time:** choose one: talk to the captains (Heat), stand in the tunnel (Authority), or tea and a sit-down (Nerve and Legs).
4. **Second half:** the same rhythm, with players reacting to first-half calls.
5. **Final whistle:** accuracy is revealed and the result decides the next path.

**Small incidents** are seen from wherever you ended up. **Big moments** (corners, free kicks, counter-attacks, penalties) let you choose a position first.

## 4. Big moments and positioning

Loop: **read the map, pick a spot, watch, call, deal with the reaction.**

The player never steers the referee directly. The game pauses on a tactical map and the player clicks where to stand. A cone previews what will be visible.

**Two layers of information**
- **Scouting notes:** team tendencies known before the match. Tendencies, not promises.
- **Live tells:** small signs on the map that anyone can spot, such as a held shirt or a taker glancing short. They may contradict the notes.

**Trade-offs**
- Close shows contact clearly but hides what happens off the ball. Wide shows everything in less detail.
- Standing in a passing lane risks being hit by the ball.
- Distance costs Legs. Your position carries into the next phase.

**Fairness:** a safe spot always gives a reasonable chance. A smart spot gives a better one if the clues were read correctly.

**Rewards for a smart read**
- **Sharper drawing:** the incident is seen in full detail.
- **Presence:** the call costs less Authority.
- **Prevention:** a spotted problem can be warned before the kick, cooling Heat and possibly stopping the foul.

If you didn't see it, you can admit that and ask the linesman, who may be wrong.

## 5. Calls

**The decision is always free and always complete:** play on, advantage, free kick or penalty, combined with no card, yellow or red. This is what accuracy marks.

**The delivery uses tools.** Tools change the consequences, never which decisions are allowed.

**Tools**
- Each referee has a set of tools, starting at 8.
- Your hand is 3 tools, drawn at random. You may keep one unused tool for the next incident, then draw back up to 3.
- Play none, some or all of them, if you can pay the Nerve.

**Shared basics (every referee starts with these five)**

| Tool | Copies | Nerve [start] | Effect |
|---|---|---|---|
| Stern lecture | 2 | 2 | The player behaves for the rest of the match, but the crowd gets time to boil |
| Captain's word | 2 | 2 | He calms his team, and expects a favour later |
| Quick restart | 1 | 1 | Cools the match, but you can't ask the linesman and the offender holds a grudge |

**Worked example [start]:** late tackle by the home captain, angry crowd. Free kick and yellow costs 6 Authority and adds 14 Heat, before Brenda's own +5 for a card. A Quick restart takes 8 Heat off again.

**Findable by anyone (later):** The stare, Theatrical whistle, Ask the linesman.

### Big Call

Play your entire hand of three on one call. It costs the Nerve of all three tools plus 3 more **[start]**, and you get one Big Call per match **[start]**. All effects get stronger and the stadium screen shows the replay immediately.

- **Right:** Heat -40, Authority +15 **[start]**, and players stop arguing for a while.
- **Wrong:** Authority -40, and every tool played backfires. This can end the match.

Saving Nerve for one late Big Call should be possible but risky: ignored small incidents must let Heat build.

## 6. Winning and losing

**Match**
- Lost if Authority reaches 0: the match is abandoned.
- Survived if you are still in charge at full time.

**Result**

| | Accurate | Inaccurate |
|---|---|---|
| **High Authority** | **Respected:** choose the next match | **Popular but wrong:** the back room takes an interest |
| **Low Authority** | **Right but hated:** hostile territory | **Out of your depth:** back to school |

The thresholds for "high" and "accurate" are **[open]**. An abandoned match skips the table and leads to a disciplinary hearing.

**Run**
- An abandoned match costs one strike. So does accuracy below 40%.
- Beating a tier's cup final gives one strike back, up to 3.
- Lost when no strikes remain.
- Won by surviving the final at the summit:
  - **Clean:** you name the right culprit.
  - **Blind:** the fixer gets away.
  - **Dirty:** you were part of the fix.

## 7. The climb

**Tiers:** 1 the parks, 2 the professionals, 3 the elite, then the summit final. Each tier ends in a cup final, the boss match. Each tier should eventually have alternative versions.

**Appointments:** league match, derby (harder, rarer reward), training week, the pub (random event), kit shop, cup final.

**Performance draws the map.** Good results give a choice. Bad results force a path. Forced paths are harder but have rewards found nowhere else, so a bad result never becomes a dead end. A strong performance returns you to the main road.

**Carries over:** Authority, strikes, tools, perks, grudges.
**Resets:** Nerve, Legs, Heat (set by the fixture).

**Recovering Authority [start]**
- Training week: +25, but no match rewards.
- Respected result: +10.
- Cup final won: half of what is missing.
- After an abandoned match: return on 40.

**Growth must be felt:** maximum Authority rises after each cup final, tools upgrade, venues grow, the art gains colour, and people you booked in tier 1 return as stars in tier 3.

## 8. What changes every run

- **Teams:** generated from a playing style, two set-piece habits and a troublemaker.
- **Story twist:** for example a betting scandal, a crackdown on dissent or a journalist following you.
- **Route:** shaped by results.
- **Grudges:** players you upset return later, sometimes at another club.
- **Culprit:** who is fixing results. Each cup final gives a clue.

**Corruption** is a temptation for every referee, not a separate style. *Brown envelope* tools are the strongest in the game, but each use leaves evidence. It is most tempting when Authority is low.

## 9. Referees

Chosen at the start of a run.

| Referee | Style | Authority | Always active | Flaw |
|---|---|---|---|---|
| **Brenda Stone**, retired PE teacher | Iron fist | 90 | Showing a card gives +2 Nerve and +5 Heat | Distant positions cost extra Legs |
| **Father Malone**, village priest | Diplomat | 80 | First calming tool each half is free, but adds a favour | Can't refuse a favour in his first match of each tier |
| **Ricky Valentine**, failed actor | Showman | 70 | A correct Big Call refunds half its Nerve | Loses extra Authority on a failed Big Call |
| **Colin**, surname unknown | Ghost | 60 | Using no tools also lowers Heat by 5 | Players sometimes forget he is there |

Brenda is first. The others unlock by playing in their style. After a match, choose one of three tools: usually two from your referee's pool and one that anyone can find.

### Brenda in detail

Starts with the five basics, two *Whistle blasts* and one *Make an example*.

| Tool | Nerve | Effect [start] |
|---|---|---|
| Whistle blast | 1 | This call costs 5 less Authority |
| Make an example | 3 | Show a red and the replay plays: Heat -30 if right, +30 if wrong |
| Take the register | 0 | If you show a card, draw 2 more tools |
| I saw that | 1 | Warn a player. The next card you show him gives +4 Nerve, whether or not the card was right |
| Zero tolerance | 2 | Your cards add no Heat for the next 3 incidents |
| Whole class stays behind | 2 | Heat -4 for every card shown this match, up to -20 |

**Perks**
- Knee supports: removes her flaw.
- Red pen: the first card of each match gives double Nerve.
- Staff room glare: tools cost 1 less while Heat is above 70.

**Intended rhythm:** let Heat build, collect Nerve from cards, then bring everything down with one huge moment.

**Known risk:** booking everyone for free Nerve. Poor accuracy should punish it. Verify by simulation.

## 10. Look and feel

**A living sketch on a hypnotic pitch.** Players are drawn in loose pen, hatching and flat marker colour. The pitch is a swirl of strong colour. The full specification is in `ART_DIRECTION.md`, with target pictures in `reference/`.

- **Main view:** a raised camera that shows the situation, Brenda's position and what she is missing. Low close-ups are for replays and Big Calls.
- **The view cone is the interface.** Bright pitch is what she sees. Bodies cast blind spots behind them. Players she can't see are dotted guesses.
- **Heat is colour and motion.** Green and blue when in control, red and orange when boiling, with a tighter and faster swirl.
- **Big Calls take over the screen:** black and yellow, rays bursting from Brenda.
- **Yellow belongs to the referee:** cards, cone and whistle.

**Tone:** dry British comedy, played straight.

## 11. First build: two separate tests

Run these independently. Neither may depend on the other.

### Test A: is one match fun?

Plain shapes only. No art shaders.

**In**
- Brenda, with her starting tools and the rest of her pool available for testing
- One fixture between two fixed teams
- Tackles, dives and shirt pulls
- Corners as the only positioning moment, with view cone and blind spots
- Authority, Heat, Nerve, Legs, hidden accuracy, Big Calls
- Full-time report. Strikes are out of this test, so accuracy below 40% is reported as a failed match

**Out:** the climb, paths, strikes, story, other referees, generated teams, perks, final art, sound beyond placeholders.

**Order**
1. Rules library and tests, no visuals.
2. Simulator with simple bots: careful, card-happy, all-in, random.
3. Match flow in Godot with buttons and text.
4. Incidents and the corner map with simple shapes.

**Questions to answer**
- Is choosing between the right call and the easy call interesting?
- Does a missed incident feel like the player's own mistake?
- Is a Big Call exciting?
- Does Brenda play in her intended rhythm, or does booking everyone win?

### Test B: can it look like this, moving?

One looping tackle in Godot. No rules, no menus. Scope and pass marks are in `ART_DIRECTION.md`.

## 12. Technical structure

- `Rules/`: plain C# library with **no Godot references**. Match state, calls, tools, effects, scoring.
- `Rules.Tests/`: unit tests for every rule in this document.
- `Sim/`: console app that plays thousands of matches with bots and reports results.
- `Game/`: Godot project. Draws state and sends input. Contains no rules.

**Principles**
- All randomness goes through one seeded generator, so any match can be replayed from its seed.
- Tools, incidents and teams are data, so numbers can be tuned without touching code.
- An incident's truth is decided first, then drawn. Drawing never decides what happened.
- What the referee can see is worked out in `Rules/` as flat 2D geometry (position, direction, cone, blind spots). The art reads that answer and never calculates its own, so the picture and the rules can't disagree.

## 13. Open questions

Section 14 has approved starting answers for the ones that block Test A.

- Exact Authority and Heat effects for each decision, by incident type and side
- Thresholds for "high Authority" and "accurate"
- How much Legs you have and what distance costs
- Exact effects of Stern lecture and Captain's word, and how favours are repaid
- What "stronger" and "backfires" mean for each tool in a Big Call
- What happens when the player runs out of time on a call
- How the mystery's clues work
- How far the view cone reaches and how wide it is
- How much of a player must be in view to count as seen
- Final title

## 14. Test A starting values

Approved to start building with. All of them are **[start]** numbers, to be tuned after the simulator has run.

### Authority and Heat for each call

Each cell is Authority / Heat. "Goes against" means the side that loses out. Rows add up: a free kick and yellow against an angry home side is (-6 +1 -1) / (+7 +5 +2) = -6 / +14, the worked example in section 5.

| Decision | Goes against home | Goes against away |
|---|---|---|
| Tackle or dive: play on | -7 / +5 | +2 / -4 |
| Tackle or dive: advantage | -4 / +3 | +2 / -3 |
| Tackle or dive: free kick, foul by the tackler | -6 / +7 | +4 / -2 |
| Tackle or dive: free kick, dive | -7 / +9 | +4 / -1 |
| Shirt pull: play on | -7 / +5 | +2 / -4 |
| Shirt pull: free kick, either way | -6 / +7 | +4 / -2 |
| Any foul in the box: penalty | -9 / +13 | +5 / -3 |
| Add for a yellow | +1 / +5 | +2 / +3 |
| Add for a red | -6 / +16 | +3 / +11 |
| Add if Heat is 50 or more | -1 / +2 | none |

- Brenda's +5 Heat for showing a card is extra.
- Tackles and dives share rows on purpose. Separate numbers would tell the player which one it was.
- A decision always says who is penalised, so a dive can be given against the player who fell.
- Playing on can't carry a card: it says nobody did anything wrong.
- Shirt pulls have no advantage option in Test A.

### Everything else

| Question | Value |
|---|---|
| Starting Authority (Brenda) | 60, at most 100 |
| Starting Heat | 45, so the first call has no clock |
| High Authority | 60 or more |
| Accurate | 65% or more |
| Partly right | The right restart with a card one step out scores half |
| Legs | 10 per match, +4 at half-time. 1 per 6 m; Brenda pays 1 extra beyond 12 m |
| View cone | 70 degrees wide, 30 m reach, sharp within 12 m |
| Counts as seen | At least half the body in view. An incident needs both players and the contact point in view |
| Smart read | A sharp view adds 2 Authority to the call, right or wrong |
| Stern lecture | The player commits no more fouls; +6 Heat |
| Captain's word | -12 Heat. The next call against his team costs 4 more Authority and 6 more Heat |
| Big Call tools | Right: the tools' numbers double. Wrong: they reverse. See the table below |
| Ask the linesman | Free in Test A, right 75% of the time, +3 Heat |
| Time runs out | Counts as play on, +5 Heat. No tools |

### What the resources do

| Resource | Level or price | Effect |
|---|---|---|
| Authority | 70 or more | Respected: every call adds 3 less Heat |
| Authority | Below 30 | Ignored: every tool costs 1 more Nerve, and nobody takes a warning |
| Heat | From 50, 70 and 85 | 20, 14 and 9 seconds to decide. Below 50 there is no clock, nor with a tool in hand that the player has never had before |
| Heat | 100 | Flashpoint: Authority -15, Heat back to 50 |
| Nerve | 2 | A quiet word with one marked pair before a kick: -6 Heat, and that pair behaves. Once per kick |
| Nerve | 1 | Look again at something seen but not sharply. Once per incident |
| Legs | 1 per 6 m | Stand somewhere else before a corner or free kick |

At half-time, one of: talk to the captains (-20 Heat), stand in the tunnel (+12 Authority), tea and a sit-down (+4 Nerve, +4 Legs). Everybody gets the usual 4 Legs back as well.

What the simulator says, over 5,000 matches each:

| Way of playing | Abandoned | Respected | Authority at the end |
|---|---|---|---|
| Careful, using everything | 0.6% | 74% | 76 |
| Never has a quiet word | 0.9% | 69% | 74 |
| Never moves before a kick | 0.4% | 67% | 74 |
| Never looks again | 0.5% | 69% | 77 |
| No tools | 3.4% | 41% | 56 |
| Always right, but no tools, words, moves or second looks | 4.1% | 33% | 49 |
| Always what the crowd wants | 0% | 3% | 100, and wrong two times in three |
| Books somebody every time | 1.7% | 9% | 74, and wrong half the time |

57% of the Careful bot's calls raise Authority and 38% lower Heat. Before this change no ordinary call could do either, and Authority started at its maximum.

There was a sprint in open play for one version. It was taken out: it asked for a snap decision before there was anything to decide.

### Free kicks

- A free kick given in open play outside the box has to be taken: it replaces the next corner, for the team that won it.
- **You mind the wall:** -5 Heat, the wall stands at 9.15 m and trouble in it moves elsewhere 67% of the time. You start beside it, a long way from the box.
- **The linesman minds the wall:** you start by the box. The wall creeps up to 7.2 m. He tells you what he saw in the wall without being asked and at no cost, but he can't help with the box.
- In the wall there is only shirt pulling, and it is a free kick. In the box it is a penalty.

### Tools and Big Calls

"The player" is always the one the call goes against. Tools are paid for before Nerve comes back.

| Tool | Normal | Right Big Call | Wrong Big Call |
|---|---|---|---|
| Stern lecture | He commits no more fouls; +6 Heat | So does his team's likeliest offender; +6 Heat | He is wound up; +6 Heat |
| Captain's word | -12 Heat; owes a favour | -24 Heat; owes a favour | +12 Heat; owes a favour |
| Quick restart | -8 Heat; he is wound up | -16 Heat; he is wound up | +8 Heat; he is wound up |
| Whistle blast | +6 Authority | +12 | -6 |
| Make an example (red only) | -30 Heat if right, +30 if wrong | -60 Heat | +30 Heat |
| Take the register (any card) | 2 more tools for the next incident | 4 more | 2 fewer |
| I saw that | His next card gives +4 Nerve | +8 | -4 |
| Zero tolerance | Cards add no Heat for the 3 incidents after this one | 6 incidents | Cards add double Heat for 3 |
| Whole class stays behind | -4 Heat per card shown, up to 5 cards | -8 | +4 |

- **Wound up** (the grudge): for the rest of the match he is twice as likely to be at fault. A lectured player can't be wound up.
- A Big Call's Authority and Heat come on top of what the call normally costs. It is right only if the restart and the card are both exactly right.
- After a right Big Call, the next call costs no Authority ("players stop arguing").
- A Big Call needs the entire hand, so a hand with *Make an example* can only be used on a red.
- A second yellow sends a player off. Players who are sent off take no further part.
- Each team has one troublemaker, involved in about a third of its incidents. The two teams are in `Rules/Data/teams.json`.

### Sight, corners and the linesman

- A player is treated as a circle 0.3 m in radius. Markers stand 1 m apart.
- In open play the referee starts 8 to 17 m away, plus 0.8 m for every Leg already spent, and within 55 degrees of side-on.
- At a corner, two of the four marked pairs show a sign. Trouble is 3 times likelier at a pair with a sign, and 2 times likelier where the attacking team likes to aim (in its scouting note).
- The linesman can be asked about any incident. His +3 Heat is added to the call.
- A sharp view is shown twice and slowly, an ordinary view once at full speed, and an unseen incident not at all.
- Trouble that a warning stops happens somewhere else instead.
- Not in Test A yet: choosing what to prepare from the team sheet.
