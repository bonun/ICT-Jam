# Feed pictures

Made from the game-design slides by `Tools/ArtGen/MemeCutter.ps1`
(source slides in `Tools/ArtGen/slides/`). Re-run it after changing a crop:

    powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutter.ps1 -Preview

then **Tools > Build Level Game Scene**. `-Preview` also writes `Tools/ArtGen/memes-preview.png`
with the drop spots drawn in red, to check they sit on the right part of each photo.

| File | Feed | Shows |
|---|---|---|
| `brainrot.png` / `brainrot_solved.png` | Brain Rot | MISSING poster with the silhouette / Triple T found |
| `meme.png` / `meme_solved.png` | Meme person | Harold, mug pixelated / Harold with the mug |
| `news.png` | Breaking News | anchors + intruder sketch (the glasses snap onto the anchor) |
| `gem.png` / `gem_solved.png` | Gem Found Peak | man reaching out / GEM ALERT |
| `hero.png` / `hero_solved.png` | Hero | strongest one vs rat, bomb vs baby / hero with glasses |

Size: 508 x 1032 screen units (written at 1.5x). Any PNG here can also be replaced by hand.
Drop spots: `puzzle.pos` / `puzzle.size` in `PhoneSceneBuilder.cs` (`LeftFeeds` / `RightFeeds`).
