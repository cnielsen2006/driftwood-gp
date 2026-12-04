# README screenshots

These shots come from the Unity Windows build (`unity/Builds/Windows/DriftwoodGP.exe`) at 1600x900, scaled to 1280x720 JPG (quality 85).
Close the Unity editor first, rebuild with `bash tools/unity.sh run DriftwoodGP.Editor.Build.Windows`, then run this from Git Bash at the repo root:

```
S=unity/Shots/readme; X="unity/Builds/Windows/DriftwoodGP.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -noCredit -quitAfter"
for t in coconut_cove glacier_bay cinder_peak; do mkdir -p $S/$t; $X -autostart -track $t -autopilot -seconds 30 -shotCount 6 -shots $S/$t; done
mkdir -p $S/menus; $X -shots $S/menus -script "screen:title;wait:4;shot:title;screen:garage;wait:2.5;shot:garage;screen:tracks;wait:2;shot:tracks"
```

Pick a lively frame per track. `magick montage $S/<track>/shot-*.png -tile 3x -geometry 520x+4+4 sheet.png` shows them side by side
(ImageMagick 7). Then convert each pick, for example
`magick $S/coconut_cove/shot-1.png -resize 1280x720 -quality 85 docs/screenshots/race-coconut-cove.jpg`.

Track Designer shots (`designer-*.jpg`, used in the README's Track Designer section):

```
mkdir -p $S/designer-race $S/designer-menus
$X -autostart -track lighthouse_point -autopilot -seconds 50 -shotCount 12 -shots $S/designer-race
$X -shots $S/designer-menus -script "screen:title;wait:3;shot:mode;screen:designerDemo;wait:3;shot:designer;screen:designerConnect;wait:3;shot:connect"
```

`designerDemo` and `designerConnect` use a canned chat and a pretend signed-in Claude Code: nothing is started or sent, and no real key or settings file is touched.
