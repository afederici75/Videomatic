"""Throwaway test: do anonymous audio downloads hold up at the app's pace?

  python3 run.py list    collect the videos into data/videos.json
  python3 run.py run     download them one at a time, then reconnect WARP
  python3 run.py report  summarise data/results.jsonl

No cookies, no user config. Each audio file is checked and deleted.
Everything under data/ stays on this machine.
"""
import itertools
import json
import random
import re
import shutil
import signal
import subprocess
import sys
import time
import tomllib
from collections import Counter
from datetime import datetime
from pathlib import Path

HERE = Path(__file__).resolve().parent
DATA = HERE / 'data'
VIDEOS = DATA / 'videos.json'
RESULTS = DATA / 'results.jsonl'
AUDIO = DATA / 'audio'
PLAYLISTS = Path.home() / 'Dev/YouTubeUtils/playlists.toml'

YTDLP = ['yt-dlp', '--ignore-config', '--js-runtimes', 'node',
         '--cache-dir', str(DATA / 'cache')]
FORMAT = 'bestaudio[abr<=96]/bestaudio/best'
TARGET = 200                # successful downloads wanted
PAUSE = (5, 10)             # seconds between videos
PROBE_EVERY = 30 * 60       # seconds between checks while refused
PROBE_LIMIT = 12 * 60 * 60  # give up waiting after this long
MAX_REFUSALS = 3
MAX_FAILURES_IN_A_ROW = 5
STEP_TIMEOUT = 30 * 60

# Checked in this order: an age gate also says "Sign in to confirm".
UNAVAILABLE = ('confirm your age', 'Private video', 'Video unavailable', 'members-only',
               'has been removed', 'has been terminated', 'This video is not available',
               'not available in your country', 'Premieres in', 'live event will begin',
               'Join this channel')
REFUSED = ('not a bot', 'HTTP Error 429', 'Too Many Requests', 'rate-limited',
           "content isn't available, try again later")


def now():
    return datetime.now().astimezone().isoformat(timespec='seconds')


def log(message):
    print(f'{now()} {message}', flush=True)


def record(**entry):
    with RESULTS.open('a') as handle:
        handle.write(json.dumps({'time': now(), **entry}) + '\n')


def warp_status():
    return subprocess.run(['warp-cli', 'status'], capture_output=True, text=True).stdout


def warp_is_off():
    return 'Disconnected' in warp_status()


def classify(text):
    for kind, markers in (('unavailable', UNAVAILABLE), ('refused', REFUSED)):
        if any(marker.lower() in text.lower() for marker in markers):
            return kind
    return 'forbidden' if 'HTTP Error 403' in text else 'error'


def call(arguments):
    """Run yt-dlp; return (exit code, stdout, warning and error lines, seconds)."""
    started = time.monotonic()
    try:
        done = subprocess.run(YTDLP + arguments, capture_output=True, text=True,
                              timeout=STEP_TIMEOUT)
        code, out, err = done.returncode, done.stdout, done.stderr
    except subprocess.TimeoutExpired:
        code, out, err = -1, '', 'ERROR: timed out'
    notes = [line for line in err.splitlines()
             if re.search(r'WARNING|ERROR|HTTP Error|Retrying', line)]
    return code, out, notes, round(time.monotonic() - started, 1)


def attempt(video_id):
    """Fetch details, then audio, as two separate calls like the app's two jobs."""
    url = f'https://www.youtube.com/watch?v={video_id}'
    result = {'id': video_id}

    code, out, notes, seconds = call(['--no-playlist', '--skip-download', '-J', url])
    result.update(details_seconds=seconds, notes=notes)
    if code != 0:
        return {**result, 'step': 'details', 'outcome': classify('\n'.join(notes))}
    length = json.loads(out).get('duration')
    result['length'] = length

    shutil.rmtree(AUDIO, ignore_errors=True)
    code, out, notes, seconds = call(
        ['--no-playlist', '--no-progress', '--no-simulate', '-f', FORMAT,
         '-o', str(AUDIO / 'audio.%(ext)s'),
         '--print', 'after_move:%(format_id)s\t%(abr)s\t%(filepath)s', url])
    result.update(download_seconds=seconds, notes=result['notes'] + notes)
    if code != 0:
        return {**result, 'step': 'download', 'outcome': classify('\n'.join(notes))}

    format_id, bitrate, path = out.strip().splitlines()[-1].split('\t')
    probe = subprocess.run(
        ['ffprobe', '-v', 'error', '-show_entries', 'format=duration',
         '-of', 'csv=p=0', path], capture_output=True, text=True)
    got = float(probe.stdout.strip() or 0)
    result.update(format=format_id, bitrate=bitrate, bytes=Path(path).stat().st_size,
                  got_length=round(got, 1))
    shutil.rmtree(AUDIO, ignore_errors=True)
    complete = length is None or got >= length - max(5, length * 0.01)
    return {**result, 'step': 'download', 'outcome': 'ok' if complete else 'short'}


def collect():
    DATA.mkdir(exist_ok=True)
    config = tomllib.loads(PLAYLISTS.read_text())
    lists = []
    for number, playlist in enumerate(config.get('playlist', []), 1):
        code, out, notes, _ = call(['--flat-playlist', '-J', playlist['url']])
        if code != 0:
            log(f'playlist {number}: not listed: {notes}')
            continue
        entries = [e['id'] for e in json.loads(out).get('entries') or []
                   if e.get('id') and e.get('title') not in ('[Private video]', '[Deleted video]')
                   and e.get('live_status') not in ('is_live', 'is_upcoming')]
        log(f'playlist {number}: {len(entries)} videos')
        lists.append(entries)
    mixed = [v for group in itertools.zip_longest(*lists) for v in group if v]
    mixed = list(dict.fromkeys(mixed))
    VIDEOS.write_text(json.dumps(mixed))
    log(f'{len(mixed)} different videos')


def wait_out_refusal(video_id):
    started = time.monotonic()
    while time.monotonic() - started < PROBE_LIMIT:
        time.sleep(PROBE_EVERY)
        if not warp_is_off():
            sys.exit('WARP came back on; stopping.')
        result = attempt(video_id)
        minutes = round((time.monotonic() - started) / 60)
        record(kind='probe', minutes_refused=minutes, **result)
        log(f'probe after {minutes} min: {result["outcome"]}')
        if result['outcome'] != 'refused':
            return True
    return False


def run():
    DATA.mkdir(exist_ok=True)
    videos = json.loads(VIDEOS.read_text())
    seen = set()
    if RESULTS.exists():
        seen = {r['id'] for r in map(json.loads, RESULTS.read_text().splitlines()) if 'id' in r}
    ok = failures = refusals = 0
    record(kind='start', candidates=len(videos))
    for video_id in videos:
        if video_id in seen:
            continue
        if ok >= TARGET:
            break
        if not warp_is_off():
            sys.exit('WARP is on; stopping.')
        result = attempt(video_id)
        record(kind='video', **result)
        outcome = result['outcome']
        ok += outcome == 'ok'
        log(f'{ok}/{TARGET} {video_id} {outcome} '
            f'{result["notes"][-1] if outcome != "ok" and result["notes"] else ""}')
        if outcome == 'refused':
            refusals += 1
            if not wait_out_refusal(video_id) or refusals >= MAX_REFUSALS:
                log('stopping after refusal')
                break
        elif outcome != 'unavailable':
            failures = 0 if outcome == 'ok' else failures + 1
            if failures >= MAX_FAILURES_IN_A_ROW:
                log('stopping: too many failures in a row')
                break
        time.sleep(random.uniform(*PAUSE))
    record(kind='end', ok=ok, refusals=refusals)
    log(f'finished: {ok} ok, {refusals} refusals')


def report():
    rows = [json.loads(line) for line in RESULTS.read_text().splitlines()]
    videos = [r for r in rows if r['kind'] == 'video']
    good = [r for r in videos if r['outcome'] == 'ok']
    print('outcomes', dict(Counter(r['outcome'] for r in videos)))
    if good:
        first = datetime.fromisoformat(rows[0]['time'])
        last = datetime.fromisoformat(videos[-1]['time'])
        hours = (last - first).total_seconds() / 3600
        size = sum(r['bytes'] for r in good)
        busy = sum(r['download_seconds'] for r in good)
        print(f'hours {hours:.2f}, ok per hour {len(good) / hours:.0f}')
        print(f'audio {sum(r["got_length"] for r in good) / 3600:.1f} h, {size / 1e9:.2f} GB')
        print(f'MB/s while downloading {size / busy / 1e6:.2f}')
        for key in ('details_seconds', 'download_seconds'):
            values = sorted(r[key] for r in good)
            print(f'{key} median {values[len(values) // 2]} max {values[-1]}')
        print('formats', dict(Counter(r['format'] for r in good)))
    notes = Counter(re.sub(r'\[youtube\] [\w-]{11}', '[youtube] <id>', note)
                    for r in rows for note in r.get('notes', []))
    for note, count in notes.most_common(25):
        print(count, note)
    for r in rows:
        if r.get('outcome') not in (None, 'ok') or r['kind'] == 'probe':
            print(r['time'], r['kind'], r.get('step'), r.get('outcome'), r.get('minutes_refused', ''))


def stop(*_):
    sys.exit('stopped by signal')


if __name__ == '__main__':
    command = sys.argv[1]
    if command == 'report':
        report()
    else:
        signal.signal(signal.SIGTERM, stop)
        signal.signal(signal.SIGHUP, stop)
        if not warp_is_off():
            sys.exit('Disconnect WARP first.')
        if command == 'list':
            collect()
        else:
            try:
                run()
            finally:
                shutil.rmtree(AUDIO, ignore_errors=True)
                subprocess.run(['warp-cli', 'connect'])
                log('WARP reconnect requested')
