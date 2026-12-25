# How a station machine sounds, and why

Everything here is worked out from what each part is made of, what moves it and what is between it and the ear. One rule holds it together:
**what is in the glass is loud, what is made of steel is quiet.** A machine this well built is not heard to work; one hears what it has to hold.

## The parts

| Part | Made of | What makes the sound | What is heard | File |
|---|---|---|---|---|
| The wormhole | nothing: bent space in a ball 2.4 m wide | it stretches and squeezes the air and the floor round it | a deep wobble, 30 to 90 Hz, its pitch and its brightness rising and falling with every swing, never at an even pace | `strain`, `surge`, in all the others |
| The globe | borosilicate glass, as thick as a hand | the wobble bends it | a faint bowed moan at 200 to 700 Hz on the strongest swings; it never rings | `strain`, `surge` |
| Coils and transformer | copper, laminated iron, oil | iron stretches twice in every period of a 60 Hz current | the hum: 120 Hz and its overtones, muffled by the oil. It sags a little under a load | `coil` |
| Flywheel | 3 t of forged steel on oil film bearings | it stores what the gate needs for its first moment | a deep body at 46 Hz and a rush of air, no rattle at all | `coil`, `coil_up`, `coil_down` |
| Coolant | water and glycol in steel pipes, two pumps in the base | flow round the bends | soft, even air, far behind the hum | `coil` |
| Corona ring and electrodes | polished aluminium, ceramic | the air breaks down, for a few thousandths of a second | small dry flicks of static, in flurries | `zap1` to `zap5`, `coil` |
| Main breaker | copper jaws in an oil tank | a spring throws them shut | one dull knock through 2 cm of steel | `coil_up`, `coil_down` |
| Screws of the plates | hardened steel rollers in grease, a servo motor and a planetary gear, all inside the cast arm | the motor's whirr and the teeth, through the casting | a soft, light whirr with a fine tick in it. Greased teeth don't clack | `clamps`, `brace1` to `brace4` |
| Dampers | oil through a narrow port | the last centimetre of the way | a breath | `clamps`, `brace1` to `brace4` |
| Plates | ceramic on steel, about 200 kg each, edged with rubber | rubber leaves the frame and comes to rest on it | nearly nothing: ceramic on rubber can't ring, and nothing strikes anything | `clamps` |
| Clamps and ring | cast and welded steel, bolted to the floor | the load comes on, and steel creeps in its joints | a low groan, once, as a ship is on its way through | `surge` |

## How loud each is

As it is heard three metres away, the loudest moment of each (LUFS, momentary), with how loud the plugin plays it already in it.

| | LUFS | |
|---|---|---|
| The gate opens: the discharge | -13 | the one big moment |
| A ship comes on: the surge | -19 | felt in the chest. With the wobble and the hum in it: -14 |
| The gate shuts | -17 | |
| The wobble under full pressure | -21 | |
| The hum while a gate is open | -24 | for hours, beside someone who works there |
| A flick of static | -27 to -35 | |
| The plates open or shut | -39 | only just made out, over the machine |
| The motor of one plate corrects | -45 | only heard by someone who listens for it |

## What moves with what

The pressure (`Rules/CorePressure.cs`) is one number for everything: the wobble's loudness and pitch, how far the hum sags, how often the lightning
jumps, how bright the ball burns, how fast the rings turn and how the plates give and brace. What is seen and what is heard swing together.
