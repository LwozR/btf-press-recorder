# How the game and the recorder talk

A mod can write and read text files in its own storage folder, and nothing else outside the game. So the two talk through two
files in a folder called `press`:

```
C:\Users\<you>\Zomboid\mod_storage\<mod>\press
```

The recorder looks for the newest `desk.txt` in every `mod_storage\beforethefall*\press`. For another mod, start it with
`--dir "<folder>"`.

Both files are lines of `key=value` and end with `end=1`. A file without that line is still being written and is read again
later. Both sides write their `beat` (milliseconds since 1970, UTC). If the game's beat is older than four seconds, the
recorder closes the microphone and ends the take.

## `desk.txt`, written by the game

| Key | Meaning |
| --- | --- |
| `beat` | the time now |
| `mic` | `off`; `cue`: listen for the word, save nothing; `rec`: record |
| `key` | `1` while the talk key is held. A word counts only if it was begun with the key held |
| `take` | the name of the take while `mic=rec` (letters, digits, `_`, `-`; at most 40) |
| `vol` | 0 to 100, how loud a recording is played |
| `lang` | `EN` or `TR` |
| `view` | `x\|y\|w\|h\|screen width\|screen height`: the viewfinder, in the game's own pixels. Without it only the voice is recorded |
| `cmd` | `number\|verb\|a\|b`, may appear several times. The numbers go up; each command is done once |

| Command | What it does |
| --- | --- |
| `play\|take\|filter` | plays a take. No filter: as it was recorded |
| `stop` | stops playing |
| `filter\|take\|filter` | makes the filtered sound ready |
| `watch\|take\|filter` | puts picture and voice together and opens the video |
| `send\|take\|filter` | makes the finished report in `films` and deletes the raw picture |
| `drop\|take` | deletes a take |
| `film\|0` or `film\|1` | picture off or on |
| `learn\|roll` or `learn\|cut` | learns the word to start or to stop: the next three things said |
| `nolearn` | stops learning |
| `forget\|roll` or `forget\|cut` | forgets a word |

Filters: `raw`, `studio`, `tv`, `radio`, `phone`, `walkie`, `vhs`, `street`, `speaker`, `signal`.

## `recorder.txt`, written by the recorder

| Key | Meaning |
| --- | --- |
| `beat` | the time now |
| `mic` | what the microphone is really doing: `off`, `cue`, `rec` |
| `level` | 0 to 10, how loud it is now |
| `voice` | `1` while somebody speaks |
| `cue`, `cut`, `miss`, `said` | counters: the word to start was heard, the word to stop was heard, something else was said, anything was said |
| `len` | the length of the running take in seconds |
| `ready` | the last take whose files are finished |
| `play` | the take that is being played |
| `learning`, `roll`, `cuts` | the word being learnt, and how often each of the two has been learnt (3 is enough) |
| `film` | `on`, `off`, or `rec` while the picture is being filmed |
| `filmerr` | why the last picture is missing, e.g. `nogame` |
| `made` | the last finished report |
| `done` | the number of the last command that was done |
| `err` | what is wrong, e.g. `nomic` |

## The files of a take

`takes\<take>.wav` is the voice, `takes\<take>_<filter>.wav` the filtered voice, `takes\<take>_film.mp4` the picture until the
report is sent, and `takes\<take>.txt` what was measured in the voice. Finished reports are `films\<take>_<filter>.mp4`.
