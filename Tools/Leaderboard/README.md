# Scroll leaderboard + itch.io upload

The game counts every scroll from **START (Level 1)** until **Level 3 is cleared**. That count is a
"run". Runs go to an online board, and **the most scrolls wins**. While someone plays, their count
shows on the board under **LIVE NOW** and updates every few seconds. When they finish, it becomes
their final score.

The board lives in a free **Supabase** database. Without it, the game works the same and the board
just says "offline".

## 1. Create the database (one time, about 5 minutes)

1. Go to <https://supabase.com>, sign in, and click **New project**. Any name and region (pick
   Singapore for Thailand) and any database password.
2. When the project is ready, open **SQL Editor** > **New query**. Paste all of
   [`supabase.sql`](supabase.sql) and click **Run**. It should say "Success. No rows returned".
3. Open **Project Settings** > **API** (or **API Keys**) and copy:
   - the **Project URL**, like `https://abcd1234.supabase.co`
   - the **anon / public** key (or the new **publishable** key, `sb_publishable_...`).
     Never use the `service_role` / secret key.
4. Paste both into `Assets/Resources/Leaderboard.json`:

   ```json
   {
     "url": "https://abcd1234.supabase.co",
     "anonKey": "eyJhbGciOi...",
     "pushSeconds": 3,
     "pollSeconds": 4
   }
   ```

The anon key ships inside the game, which is normal for Supabase. The table can't be written
directly (row level security). Every score goes through `submit_run`, which only lets the count go
up, at most about 6 scrolls per second of real play time.

### Check it works
Press Play in Unity from MainMenu, type a username, press START and scroll a few times. In Supabase
> **Table Editor** > `runs`, a row appears with `status = playing`, and its count goes up every
few seconds. Clear Level 3 (or press **F9** in the Editor on Level 3) and the row turns `finished`.
The results card then shows your rank.

To clear test data: **SQL Editor** > `delete from runs;`

## 2. Build the files for itch.io

1. **Unity Hub** > **Installs** > the `6000.6.5f1` gear > **Add modules** > tick
   **WebGL Build Support** > Install. This is needed once for the browser build.
2. In Unity: **Tools > Build Game (itch.io: WebGL + Windows)**. The first WebGL build takes a while.
3. You get two files in `Builds/`:
   - `ICT-Jam-WebGL.zip`, to play in the browser (`index.html` is at the root of the zip)
   - `ICT-Jam-Windows.zip`, a Windows download

The build uses the scenes ticked in **File > Build Profiles** (MainMenu, LevelGameScene,
Level2Scene, Level3Scene), exactly as saved. Save the scenes first; the menu asks if they aren't.

Optional local test of the WebGL build: unzip it, then in that folder run
`python -m http.server 8000` and open <http://localhost:8000>.

## 3. Upload to itch.io

1. <https://itch.io/game/new>
2. **Kind of project**: **HTML**
3. **Uploads**:
   - `ICT-Jam-WebGL.zip`: tick **This file will be played in the browser**
   - `ICT-Jam-Windows.zip`: tick **Windows** (a download)
4. **Embed options**: **Viewport dimensions** 1280 × 720, tick **Fullscreen button**. Leave
   *SharedArrayBuffer support* off.
5. Save as **Draft** first, open the page, and play once to check: START, a few scrolls, the
   LEADERBOARD button shows your live run. Then set **Visibility** to **Public**.

## Notes
- In the browser, the Level 3 evidence clip plays at normal 100% volume. The extra boost only
  works in the Windows build.
- Usernames are 3–16 characters: `A-Z a-z 0-9 _ .` (Thai typing doesn't work in WebGL text
  fields). The first time, players get `scroller1234` and can change it on the main menu.
- Going back to the main menu mid-run abandons that run. Retry keeps it going.
