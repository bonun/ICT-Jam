-- ICT-Jam scroll leaderboard (Supabase / Postgres).
-- Paste this whole file into Supabase > SQL Editor > New query, then Run. Safe to run again.
--
-- One row per run (START on Level 1 .. Level 3 cleared). The game calls two functions:
--   submit_run(...)  every few seconds while playing, and once more with p_finished = true
--   get_board(...)   while a leaderboard is on screen
-- Nobody can write the table directly (row level security, no insert/update policy):
-- every write goes through submit_run, which checks the numbers.

create table if not exists public.runs (
  id          uuid primary key,
  player_id   uuid not null,
  name        text not null check (name ~ '^[A-Za-z0-9_.]{3,16}$'),
  scrolls     integer not null default 0 check (scrolls >= 0),
  status      text not null default 'playing' check (status in ('playing', 'finished')),
  started_at  timestamptz not null default now(),
  updated_at  timestamptz not null default now(),
  finished_at timestamptz
);

create index if not exists runs_finished_idx on public.runs (status, scrolls desc);
create index if not exists runs_live_idx     on public.runs (status, updated_at desc);
create index if not exists runs_player_idx   on public.runs (player_id);

alter table public.runs enable row level security;
drop policy if exists "runs are public to read" on public.runs;
create policy "runs are public to read" on public.runs for select using (true);
-- (no insert / update / delete policy on purpose)

-- Create or update a run. Ignored when: wrong player, run already finished, bad name.
-- Scrolls only go up and are capped at a human rate (6 per second since the run started, + 30).
create or replace function public.submit_run(
  p_run uuid, p_player uuid, p_name text, p_scrolls integer, p_finished boolean)
returns void
language plpgsql
security definer
set search_path = public
as $$
declare
  r       public.runs;
  cap     integer;
  clean   text := left(coalesce(p_name, ''), 16);
begin
  if clean !~ '^[A-Za-z0-9_.]{3,16}$' or p_scrolls is null or p_scrolls < 0 then
    return;
  end if;

  select * into r from public.runs where id = p_run;

  if not found then
    insert into public.runs (id, player_id, name, scrolls, status, finished_at)
    values (p_run, p_player, clean, least(p_scrolls, 30),
            case when p_finished then 'finished' else 'playing' end,
            case when p_finished then now() else null end);
    return;
  end if;

  if r.player_id <> p_player or r.status = 'finished' then
    return;
  end if;

  cap := floor(extract(epoch from (now() - r.started_at)) * 6)::integer + 30;

  update public.runs set
    name        = clean,
    scrolls     = greatest(r.scrolls, least(p_scrolls, cap)),
    status      = case when p_finished then 'finished' else 'playing' end,
    finished_at = case when p_finished then now() else null end,
    updated_at  = now()
  where id = p_run;
end;
$$;

-- The board: top 50 finished (each player's best run), runs being played right now
-- (updated in the last 20 s), and the asking player's best + rank.
create or replace function public.get_board(p_player uuid)
returns json
language sql
stable
security definer
set search_path = public
as $$
  with best as (
    select distinct on (player_id) player_id, name, scrolls, finished_at
    from public.runs
    where status = 'finished'
    order by player_id, scrolls desc, finished_at asc
  ),
  ranked as (
    select player_id, name, scrolls, finished_at,
           rank() over (order by scrolls desc, finished_at asc) as rank
    from best
  )
  select json_build_object(
    'top', coalesce((
      select json_agg(json_build_object('rank', rank, 'name', name, 'scrolls', scrolls,
                                        'me', player_id = p_player) order by rank)
      from (select * from ranked order by rank limit 50) t), '[]'::json),
    'live', coalesce((
      select json_agg(json_build_object('name', name, 'scrolls', scrolls,
                                        'me', player_id = p_player) order by scrolls desc)
      from (select * from public.runs
            where status = 'playing' and updated_at > now() - interval '20 seconds'
            order by scrolls desc limit 20) l), '[]'::json),
    'me', coalesce((
      select json_build_object('rank', rank, 'name', name, 'scrolls', scrolls, 'me', true)
      from ranked where player_id = p_player), json_build_object('rank', 0)),
    'finished', (select count(*) from best)
  );
$$;

revoke all on public.runs from anon, authenticated;
grant select on public.runs to anon, authenticated;
grant execute on function public.submit_run(uuid, uuid, text, integer, boolean) to anon, authenticated;
grant execute on function public.get_board(uuid) to anon, authenticated;
