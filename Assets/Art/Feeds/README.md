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

## Level 2 (`Level2Scene`)

Cut from the Level 2 design slides (`Tools/ArtGen/slides/`) by
`powershell -ExecutionPolicy Bypass -File Tools/ArtGen/MemeCutterL2.ps1 -Preview`, then
**Tools > Build Level 2 Scene**. Crops and placement are at the top of that script.

| File | Feed | Shows |
|---|---|---|
| `neuron.png` / `_solved` | Left 1, Neuron Activation | empty plate + bored monkey / banana + activated monkey |
| `firebeat.png` / `_solved` | Left 2, Fire Beat | beach piano, nobody playing (fire shaded off the edge) / pianist + fire |
| `lightout.png` / `_solved` | Left 3, Light Out | dark hooded figure / screaming baby (its bucket is the worn reward) |
| `youtuber.png` / `_solved` | Left 4, Youtuber Reaction | reaction short, black half / Evil Larry in it |
| `heaven.png` / `_solved` | Left 5, สวรรค์ชั้นลวง | the priest (die-cut) / portal + tears |
| `mrbid.png` / `_solved` | Right 1, MR. บิด | sad swing (pasted banana smudged out) / Feastables face |
| `cinema.png` / `_solved` | Right 2, Absolute Cinema | ABSOLUTE CINEMA / ABSOLUTE NOTHING |
| `cinema_pool.png` | Absolute Cinema comment | the pool meme: drop the empty bucket on it for water |
| `thisisfine.png` / `_solved` | Right 3, This is fine | cold room (bubble + pasted flashlight removed) / on fire |
| `deadinternet.png` | Right 4, Dead Internet Theory | emoji comment + comment list (no puzzle) |
| `flashbang.png` / `_solved` | Right 5, Flashbang | Scout with the flashbang / white-out cat (goes off by itself) |

## Level 3 (`Level3Scene`)

Cut by `Tools/ArtGen/MemeCutterL3.ps1 -Preview`, then **Tools > Build Level 3 Scene**.

| File | Feed | Shows |
|---|---|---|
| `evidence.png` | Left 1, คลิปหลักฐาน | the Discord call (forced clip: nothing scrolls, the right phone shows static) |
| `fun.png` / `_solved` | Left 2, ไอฝุ่น Class ซ้อน | with the clipboard / holding up the F |
| `eiao.png` / `_solved` | Right 1, จารย์เอี่ยว ตรวจงาน | waiting to grade / laughing with the F paper |
| `sakamoto.png` / `_solved` | Right 2, ภาพเก่าจารย์เอี่ยว | REAL LIFE / Anime (after 5 snacks) |
