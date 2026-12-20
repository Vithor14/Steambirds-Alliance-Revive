# AIs of the open world

Put here the AI files made for units of the open world (`Server\world.json`). The open world gives every unit the generic chase
AI (`generic\generic_chase.json`) until a file here, or an AI chosen for it, replaces it. See `Server\ai\README.md`.

Since 0.13.0 this folder also holds the AIs of 20 world bosses (`<unit>_ai.json`: crawler, gargantua, hypnotist, jester, kaiju,
kaiju3B, kraken, notra, pharaoh, phoenix5, raceboss, raijin, raijin3B, solarissun, spiderboss, sprinkles, tank, teslahq, thunderboss and
thunderboss3B). Each one goes through the gun groups its unit data names, one state per group, and fires everything, faster, near the
end of the boss's health. They are reconstructions (the original AI is not in the game files), so a host can choose another AI for any of
those bosses in Server > Open world. An AI whose `units` list names a unit is the open world's default for that unit (when exactly one does).

Kai (`kaiju_ai`) has a first phase since 0.18.0: it is shielded while the Hydrosphere on it (`kaijubigbubble_ai`) lives, and two Water Serpents
(`kaijuminion_ai`) wander in straight steps, stop and turn, then straight ahead, and go after a player within 8 units the same way; every 30 seconds two more come when none is left (three in the upgraded phase). Before every wave of bombs two volleys of
three small Tidal Cannons (`kaijuspraylefty_ai`) appear inside the blue ring, 8 units from Kai, the second one 15 degrees farther counter-clockwise: each turns to the nearest player,
sprays for 2 seconds and blows up, and cannot be hurt. Then six Timed Bombs (`kaijubigbubblebomb_ai`) fly out of Kai's center past the blue ring and blow up
10 seconds later. One that is shot down before that cannot be hurt for 6 seconds and follows the closest player; led inside the blue ring, its blast
destroys the Hydrosphere. While it is up, the round starts over 8 seconds after each wave, so new bombs come about every 22 seconds. Two seconds before each wave blows up three Sirens (`kaijuringminion_ai`) appear inside the blue ring and circle Kai clockwise for 10 seconds, closing in to its body. When the first wave blows up three big Tidal Cannons (`kaijuspraylefty2_ai`) appear around it, facing outward: they wander, always
spraying, until a player is in the cone in front of them, then lock on that player and creep after them.
When the Hydrosphere breaks everything Kai has out vanishes, Kai can be hurt and holds still, and six bubbles (`kaijububblemedium`) fly out of its center, firing, to a triangle
around it: three to the corners, 14 units away (`kaijububblemedium_corner_ai`), and three to the middle of the sides, 7 units away (`kaijububblemedium_side_ai`).
Three small ones (`kaijububblesmall_ai`) chase the nearest player in wide turns for 10 seconds and vanish; three more come every 8 seconds.
6 seconds after the triangle is whole the bubbles weave the Breathing Vortex for two cycles, following Kai's states (`inhale_1` to `exhale_2`), all at 4 units per second:
the outer trio spirals clockwise in to the inner ring and glides on along it, the inner trio spirals counter-clockwise through Kai's middle and out to the corners, and the triangle flips upside down, holds there for 4 seconds (`inverted`) and flips back. At 75%, 50% and 25% health (once each) Kai stops, fires seven red circles around it and dashes
through them in star order, spinning, then fires its blast; at 5% it never stops dashing. After the dash or the dance, two waves of three Tidal Destroyers (`kaijugiantlefty_ai`) rush out of it along straight lanes and vanish 40 units from it (at or under 50% health, three waves a second apart of one ahead of Kai and one behind it),
and Kai goes back to its first phase; at or under 50% health Kai turns clockwise instead of facing the player (outside its dash), and that phase is upgraded, with no Timed Bombs or small Tidal Cannons, with three grenade hands 10 seconds in (`kaijugrenadelefty_ai`: each wanders, firing a burst and throwing a grenade every 3 seconds, until a player comes within 9 units of it or hits it, then they creep after the nearest player, give up and fly back past 18 units from the player or from Kai, and throw a grenade, `kaijugrenade_ai`, after each burst), with four orbs (`kaijubigbubble2bubble_ai`, northeast, southeast, southwest and northwest) and, 10 seconds in, four
spear missiles (`kaijubigbubble2missile_ai`, north, east, south and west; each turns clockwise on the spot until a player comes within 7.5 units, locks on them and loses them past 9, or blows up after 10 seconds with nobody) that leave a trail of slow bullets, burst in the bombs' spiral, come back 10 seconds after they blow up, and that a pilot can lure into the orbs to down them (that blast, and the one of a missile still out when the triangle phase starts, has no spiral; one that reaches the edge of the blue ring blows up there, with it); the Shielded Sphere (`kaijubigbubble2_ai`, an invisible speaker) says "Damage detected." as each orb gets back, and when all four orbs are back in Kai the Hydrosphere goes. Its hands come in a cycle: two half circles of small hands ahead of Kai (`kaijulefty_ai`), then four big hands facing the four ways (`kaijuboth_ai`), and again 10 seconds after those go.

The Time Ghost (`clockboss`) has a fight made for it since 0.16.0 and left the list above: `time_ghost_ai` with the
`time_ghost` formation (`..\..\formations\world\time_ghost.json`), `time_ghost_number_ai` for its twelve numbers and
`time_ghost_hour_ai` / `time_ghost_minute_ai` for its hands.
