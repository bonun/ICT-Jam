# Feed pictures

The team's art, imported by name with `Tools/ArtGen/ImportArt.ps1`:

    powershell -ExecutionPolicy Bypass -File Tools/ArtGen/ImportArt.ps1 -Source "<art folder>"

then **Tools > Build Level Game Scene**. (`Tools/ArtGen/MemeCutter.ps1` made the older placeholder
versions from the design slides; running it again would overwrite this art.)

| File | Source name | Feed | Shows |
|---|---|---|---|
| `brainrot.png` / `brainrot_solved.png` | `LeftPhone_Before1` / `LeftPhone_After1` | Left 1, Brain Rot | empty stage / Triple T on the stage |
| `brainrot_silhouette.png` | made from `Element_For_LeftPhone1` | Brain Rot | black "MISSING" shape where he goes |
| `meme.png` / `meme_solved.png` | `LeftPhone_Before2` / `LeftPhone_After2` | Left 2, Meme | sad, no mug / happy with the cat mug |
| `news.png` / `news_solved.png` | `RightPhone_Before1` / `RightPhone_After1` | Right 1, News | anchor without / with glasses |
| `gem.png` / `gem_solved.png` | `RightPhone_Before2` / `RightPhone_After2` | Right 2, Gem | open empty hand / magnifier + diamond |
| `hero.png` / `hero_solved.png` | `RightPhone_Before3` / `RightPhone_After3` | Right 3, Hero | strongest one vs rat / "Nah, I'd win" |

Size: 508 x 1032 (the phone screen, 1:1). Any PNG here can also be replaced by hand.
Drop spots: `puzzle.pos` / `puzzle.size` in `PhoneSceneBuilder.cs` (`LeftFeeds` / `RightFeeds`),
in screen units from the centre (x right, y up): `pos = (imageX - 254, 516 - imageY)`.
