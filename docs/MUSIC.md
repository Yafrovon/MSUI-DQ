# Ten Suno prompts for the campaign and Blackrock Depths

The game already includes [the complete project soundtrack](ACTION-MUSIC.md). These prompts are for players making optional replacements. Start with **01, 09 and 10**. Play the first on the walk out of the abbey, the second in a full pack fight, and the third when the sky turns over Garrick. If you can hear a caster wind up and pick out a voice through the shotgun fire, the arrangement is working.

Choose **Instrumental**. Paste one block per track. Aim for 2–4 minutes with a steady opening and ending. Keep two takes you like for long areas. The common thread is a low, slightly uneven drum pulse. Give each place its own sound above that pulse.

## 01 · Northshire · Abbey Bells

```text
Instrumental dark pastoral fantasy game underscore, 88 BPM, 4/4. Sun on wet grass and something wrong at the edge of the vineyard. Start with soft plucked gut strings marking an uneven 3+3+2 rhythm over a warm low cello drone. A muted frame drum comes in under the second phrase. One faraway abbey bell every sixteen bars, a two-note wooden flute answer, then long stretches of just the pulse. Intimate, uneasy, spacious. No vocals, guitars, big swells or ending flourish. Return to the opening groove.
```

## 02 · Elwynn · Beneath the Oaks

```text
Instrumental woodland dark folk and atmospheric trip-hop, 98 BPM. A rolling hand drum under a repeating pizzicato viola figure, brushed shakers like leaves, a soft round bass note landing just behind the beat. A low wooden flute briefly peeks through the canopy. Alternate eight bars of open, warm harmony with eight bars of creeping minor tension, keep the feet moving through both. Leave the center clear for dialogue. No vocals, rock kit, bright cymbals or dramatic climax. Loop-friendly.
```

## 03 · Westfall · Dust and Iron

```text
Instrumental frontier folk noir with a dry breakbeat, 104 BPM. Wind whipping through an abandoned farm. Boot heel on wood, deadened kick, rattling seeds and a creaking bowed fiddle drone. A palm-muted baritone guitar picks a spare, dusty syncopation. Let the bass skip a beat every fourth bar. Trade the guitar for a low fiddle pulse halfway through while the rhythm keeps walking. Sun-bleached, lonely, dangerous. No singing, guitar solos, big snares or cinematic ending.
```

## 04 · Deadmines · Below the Waterline

```text
Instrumental subterranean dub and dark acoustic percussion, 106 BPM. Wooden hull knocks in a lopsided pattern against a steady low kick, short damped chain taps on the offbeats, hollow upright bass and a bowed metal drone. A tiny plucked-string phrase echoes down the tunnel and dissolves. Briefly strip back to bass and timber, bring the percussion back one piece at a time. Claustrophobic but nimble. No sea shanty, voices, crashing cymbals or huge drops. End on the same groove.
```

## 05 · Stormwind · The Last Watch

```text
Instrumental gothic chamber music with restrained marching percussion, 112 BPM. Empty stone streets at night. Low strings in short repeating eighth notes, felt mallets on deep drums, a distant muffled side drum that misses every other downbeat. A small pipe organ holds dark shifting chords behind the rhythm. Let a lone horn sound once in the distance, then make room for the strings again. Urgent, mournful, disciplined. No choir, vocals, triumphant brass fanfare or trailer hits. Steady ending.
```

## 06 · BRD prison · Count the Chains

```text
Instrumental minimal industrial dark ambient, 92 BPM. A low heartbeat kick and two dry chain clicks form a repeating cell. Air moving through iron pipes, a soft bass pulse and bowed double bass harmonics ringing somewhere behind stone. Every eight bars move one click off the grid and leave a beat empty. Long shadows, close walls, patient forward motion. Very sparse midrange, controlled low end. No vocals, distorted guitars, alarms or sudden impacts. Settle back into the heartbeat.
```

## 07 · BRD foundry · Hammer Shift

```text
Instrumental industrial techno with acoustic foundry percussion, 118 BPM. A piston-like bass pattern in straight eighths under a syncopated three-hit pattern of damped anvil taps. A short breath of steam on alternating upbeats, low toms answering in the gaps. Slowly open and close a filtered analog synth over sixteen bars. Relentless machine motion at moderate volume. Keep metal sounds dark and rounded. No vocals, harsh treble, EDM builds, drops or guitar wall. Finish in motion.
```

## 08 · BRD throne · Ashen Court

```text
Instrumental dark royal processional, 96 BPM, heavy half-time feel. A low bowed string ostinato, slow bronze drum, bass viol and far-off organ pedals. Sparse bass trombone chords rise from beneath the floor, then recede. Let a dry small drum double the pulse for four bars at a time. Imperial, ancient, oppressive, with huge spaces between gestures. Keep the center open and the loudness even. No choir, vocals, heroic melody or orchestral finale. Return to the low strings.
```

## 09 · Pack combat · Break the Line

```text
Instrumental dark fantasy breakbeat, 124 BPM, immediate groove. Tight kick, ghosted snare, low toms and a gritty pulsing bass in short bursts. Chopped cellos accent groups of three against the steady four. Every eight bars remove one layer for two bars so the rhythm breathes, then change the bass answer. Fast legs, cool head. Energy from syncopation, room for gunfire and speech, restrained treble. No vocals, sustained guitar riffs, cymbal wash, long intro or big drop. End on the beat.
```

## 10 · Boss reveal · When the Sky Turns

```text
Instrumental doom-folk and industrial boss score, 132 BPM with a massive 66 BPM half-time stomp. Open on one deep cracked bell over a descending bowed bass tone. Bring in the stomp within two bars. Enormous low drums, a short serrated cello rhythm, and a few widely spaced distorted baritone guitar chords. Keep the guitar silent between answers. After sixteen bars pull back to the pulse and bell, then bring the drums back heavier. Ominous, deliberate, playable under speech. No singing, choir, solos, double kick or trailer finale.
```

## Overriding the bundled tracks

Put your own MP3 or Ogg Vorbis exports directly in `_work/music/` at the repository root. Start the filename with the two-digit slot above and a space, dash or underscore, for example `01 Abbey Bells.mp3`, `01 Abbey Bells B.mp3` and `10-When the Sky Turns.ogg`. Restart the game. Multiple takes in one slot shuffle. Keep the files local. The game preloads them, so start with a few takes per area.

Slots 01–08 replace the background playlist for their location. Slot 09 is for sustained pack fights and 10 takes priority for bosses. Each slot you leave empty keeps its bundled music. Use the Action Music slider to adjust the whole mix. No pack rebuild is needed.

### Optional fight overrides

Use `09@foundry Machine Fight.mp3` to score sustained combat only in the foundry, or `10@hogger Chase.mp3` to score a particular boss. A space separates the scope and title. The area is one of `northshire`, `elwynn`, `westfall`, `deadmines`, `stormwind`, `prison`, `foundry` or `throne`. Bosses use the encounter key from `data/encounters`, including `garrick-padfoot` and `ring-of-law`.

A fight needs at least three active enemies nearby for three seconds. Once the group thins out, the score holds briefly before returning to the area. The music picks up where it left off. Boss tracks start fresh at each entrance. Turn Action music off for client zone music alone.
