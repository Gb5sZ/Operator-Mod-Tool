OPERATOR MOD TOOL 1.1.1
=======================

The program comes empty and works with any MelonLoader mod. Download the ZIP of
each mod you want.

HOW TO USE
1. Extract the program's whole ZIP to a folder.
2. Close OPERATOR.
3. Open "Operator Mod Tool" and drag each mod's ZIP into the window.
   Do not extract the mod's ZIP. You can drag several at once.
4. Open the game. The first launch takes a few minutes and needs internet.
   A black window shows scrolling text: that is normal, do not close it.

The list only shows what you installed from here. Already have mods installed
some other way? Drag their ZIPs in: the program replaces them and lists them.

REMOVING ALL MODS
More > Clean the game. Removes every mod and MelonLoader. Your saves stay.

UPDATING A MOD
Drag the new version's ZIP into the window.

CO-OP
The game compares every player's mods. Compare "Your mods code" at the bottom
of the program: same code = same mods, same versions.

REQUIREMENTS
- Windows 10 or 11 and OPERATOR on Steam.
- .NET 6 and .NET 8, free, from Microsoft. If missing, the program tells you
  and installs them with winget, if you accept.

IF WINDOWS WARNS YOU
The program is new and not digitally signed, so "Windows protected your PC"
may appear. Only continue if you got the ZIP from the program's official page.
If your antivirus reports a threat, do not turn it off: send the author the
name shown in Windows Security > Protection history.

ERROR 0x800711C7 IN THE BLACK WINDOW
"An Application Control policy has blocked this file". This is almost always
Smart App Control in Windows 11, which blocks unsigned files. Windows has no
exception for a single program. Turning it off lowers the protection of your
whole PC and may be hard to undo: the choice is yours. It is in Windows
Security > App & browser control. On a work or school PC, talk to whoever
manages it.

BEPINEX
Does not work together. If it is in the game folder, the program changes
nothing.

WHAT IT DOES ON YOUR PC
- Puts MelonLoader 0.7.5 and the mods in the game folder. Does not use the
  internet, except to install .NET if it is missing. Brasil EB replaces
  game files and keeps the originals in _BrasilEB_backup. Remove restores them.
- Does not keep running, does not start with Windows and sends no data.
- Portuguese on Portuguese Windows, English on any other language.
- Open source (GPL-3.0): https://github.com/Gb5sZ/Operator-Mod-Tool

CREDITS
- Operator Mod Tool, by Gb5. Code written with AI assistance (Claude).
- MelonLoader, by Lava Gang (Apache 2.0). Cpp2IL, by Sam Byass (MIT).
Unofficial project, not affiliated with VECTOR INTERACTIVE.
