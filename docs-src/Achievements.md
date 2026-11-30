<p align="center"><img src="images/achievements.png" width="900" alt="The Achievements window: the unlocked ones as a dated journal, the locked ones in a panel beside it"></p>

SpaceSharp has achievements, twenty-six of them, since 2.6 (five came with 2.7). They change nothing about how the app works; they are there for the people who notice that their drive was read in four seconds, or that they have a file nobody has touched since 2014.

## Where they show up

- **A toast** in the corner of the map announces a new one for seven seconds, with its name and what earned it. Click the toast to open the Achievements window.
- **About › Achievements**, or the **T** key, opens them as a journal: the ones you have down a dated line, newest first, each with what earned it, and beside it a **Still out there** panel that draws the ones you do not have as a small map, the way the app draws a drive: a frame for each kind (between two scans, scanning, what a scan finds, cleaning up, around the app, and the last one) and a box with the name of each locked achievement, larger the more it asks for. Click a box to turn it amber and peek at its hint under the map; click again to hide it.
- **Collector**, the last one, opens a small window instead of a toast, and unlocks the **Gold** theme in Settings › Appearance ([Palettes and looks](Palettes-and-Looks#looks)).

<p align="center"><img src="images/achievement-toast.png" width="900" alt="A toast announcing an achievement"></p>

## The list

The names are not a secret; the hints are, until you earn them or peek. A few, for flavor:

| Name | Earned by |
|---|---|
| Speedrun | A whole drive read from the file table in under five seconds |
| The Long Way Round | Walking a whole drive folder by folder with the file table right there |
| Terabyte Club | Scanning a drive of a terabyte or more |
| Full House | Scanning a drive with 1% or less free |
| Mirror, Mirror | Comparing a scan with its own save |
| Collector | Every other achievement |

The rest: Night Shift, Encyclopedia, Deep Dive, Regular, Breathing Room, Spring Cleaning, Hoarder, Whale, Hall of Mirrors, Dust, Nothing Happened, Plot Twist, Tourist, Polyglot, Archaeologist, and from 2.7 Twins, Tidy, Second thoughts, Housekeeper and Painter, which belong to the duplicate finder, the empty folder list, the delete questions, Safe to clear and the palette editor.

## Where they are kept

`%LocalAppData%\SpaceSharp\achievements.json`: the unlocked ones with the time each was earned, and the few counters some of them need (scans of the same drive, language changes). Delete the file to start over; there is no reset button on purpose. The pretend PC that the screenshots use (`--mock`) has its own in-memory list with four mild ones unlocked, so pictures spoil nothing and never touch your file.
