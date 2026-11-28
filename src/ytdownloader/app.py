#!/usr/bin/env python3
"""YT Downloader's local Python backend and command-line client.

CLI:  python -m ytdownloader list URL
      python -m ytdownloader get URL [--mode combined|video|audio] [--height 1080] [--out DIR]
"""
import ctypes, os, sys, re, json, time, uuid, secrets, shutil, threading, subprocess
from ctypes import wintypes
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler
from urllib.parse import urlparse, parse_qs

from .paths import BIN_DIR, DATA_DIR, LOG_FILE, SETTINGS_FILE
from .tool_setup import install_tools

if sys.stdout is None: sys.stdout = open(os.devnull, "w")
if sys.stderr is None: sys.stderr = open(os.devnull, "w")

NOWIN = getattr(subprocess, "CREATE_NO_WINDOW", 0)
CREATE_SUSPENDED = 0x00000004
ENV = dict(os.environ, PATH=BIN_DIR + os.pathsep + os.environ.get("PATH", ""), PYTHONIOENCODING="utf-8")
LOCK = threading.RLock()
SETUP = {"state": "checking", "message": "Preparing the app...", "percent": 0, "error": ""}
SETUP_THREAD = None


class UserError(Exception):
    pass


# ---------------------------------------------------------------- logging
def log(msg):
    try:
        if os.path.exists(LOG_FILE) and os.path.getsize(LOG_FILE) > 1_000_000:
            os.replace(LOG_FILE, LOG_FILE + ".old")
        with open(LOG_FILE, "a", encoding="utf-8") as f:
            f.write(time.strftime("%Y-%m-%d %H:%M:%S ") + str(msg) + "\n")
    except Exception:
        pass


# ---------------------------------------------------------------- first-run setup
def set_setup(state, message, percent=None, error=""):
    with LOCK:
        SETUP.update(state=state, message=message, percent=percent, error=error)


def setup_worker():
    try:
        install_tools(BIN_DIR, set_setup)
    except Exception as e:
        log("runtime setup failed: %r" % e)
        set_setup("error", "Setup could not finish.", None, str(e))


def start_setup():
    global SETUP_THREAD
    with LOCK:
        if SETUP_THREAD and SETUP_THREAD.is_alive():
            return
        SETUP.update(state="checking", message="Checking required tools...", percent=0, error="")
        SETUP_THREAD = threading.Thread(target=setup_worker, daemon=True)
        SETUP_THREAD.start()


def setup_status():
    with LOCK:
        return dict(SETUP)


# ---------------------------------------------------------------- tools
def tool(name):
    exe = name + (".exe" if os.name == "nt" else "")
    p = os.path.join(BIN_DIR, exe)
    return p if os.path.isfile(p) else shutil.which(name)


def run_tool(args, timeout=60):
    return subprocess.run(args, capture_output=True, text=True, encoding="utf-8", errors="replace",
                          timeout=timeout, env=ENV, creationflags=NOWIN)


class _WindowsProcessJob:
    JOB_OBJECT_EXTENDED_LIMIT_INFORMATION = 9
    JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000

    def __init__(self):
        self.kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
        self.kernel32.CreateJobObjectW.argtypes = [ctypes.c_void_p, wintypes.LPCWSTR]
        self.kernel32.CreateJobObjectW.restype = wintypes.HANDLE
        self.kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
        self.kernel32.CloseHandle.restype = wintypes.BOOL
        self.kernel32.TerminateJobObject.argtypes = [wintypes.HANDLE, wintypes.UINT]
        self.kernel32.TerminateJobObject.restype = wintypes.BOOL
        self.handle = self.kernel32.CreateJobObjectW(None, None)
        if not self.handle:
            raise ctypes.WinError(ctypes.get_last_error())
        self.closed = False

        class BasicLimitInformation(ctypes.Structure):
            _fields_ = [
                ("PerProcessUserTimeLimit", ctypes.c_longlong),
                ("PerJobUserTimeLimit", ctypes.c_longlong),
                ("LimitFlags", wintypes.DWORD),
                ("MinimumWorkingSetSize", ctypes.c_size_t),
                ("MaximumWorkingSetSize", ctypes.c_size_t),
                ("ActiveProcessLimit", wintypes.DWORD),
                ("Affinity", ctypes.c_size_t),
                ("PriorityClass", wintypes.DWORD),
                ("SchedulingClass", wintypes.DWORD),
            ]

        class IoCounters(ctypes.Structure):
            _fields_ = [
                ("ReadOperationCount", ctypes.c_ulonglong),
                ("WriteOperationCount", ctypes.c_ulonglong),
                ("OtherOperationCount", ctypes.c_ulonglong),
                ("ReadTransferCount", ctypes.c_ulonglong),
                ("WriteTransferCount", ctypes.c_ulonglong),
                ("OtherTransferCount", ctypes.c_ulonglong),
            ]

        class ExtendedLimitInformation(ctypes.Structure):
            _fields_ = [
                ("BasicLimitInformation", BasicLimitInformation),
                ("IoInfo", IoCounters),
                ("ProcessMemoryLimit", ctypes.c_size_t),
                ("JobMemoryLimit", ctypes.c_size_t),
                ("PeakProcessMemoryUsed", ctypes.c_size_t),
                ("PeakJobMemoryUsed", ctypes.c_size_t),
            ]

        self.kernel32.SetInformationJobObject.argtypes = [
            wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD
        ]
        self.kernel32.SetInformationJobObject.restype = wintypes.BOOL
        info = ExtendedLimitInformation()
        info.BasicLimitInformation.LimitFlags = self.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        if not self.kernel32.SetInformationJobObject(
            self.handle, self.JOB_OBJECT_EXTENDED_LIMIT_INFORMATION,
            ctypes.byref(info), ctypes.sizeof(info)
        ):
            error = ctypes.WinError(ctypes.get_last_error())
            self.close()
            raise error

    def assign(self, process):
        self.kernel32.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        self.kernel32.OpenProcess.restype = wintypes.HANDLE
        self.kernel32.AssignProcessToJobObject.argtypes = [wintypes.HANDLE, wintypes.HANDLE]
        self.kernel32.AssignProcessToJobObject.restype = wintypes.BOOL
        process_handle = self.kernel32.OpenProcess(0x0100 | 0x0001, False, process.pid)
        if not process_handle:
            raise ctypes.WinError(ctypes.get_last_error())
        try:
            if not self.kernel32.AssignProcessToJobObject(self.handle, process_handle):
                raise ctypes.WinError(ctypes.get_last_error())
        finally:
            self.kernel32.CloseHandle(process_handle)

    def resume(self, process_id):
        class ThreadEntry32(ctypes.Structure):
            _fields_ = [
                ("dwSize", wintypes.DWORD),
                ("cntUsage", wintypes.DWORD),
                ("th32ThreadID", wintypes.DWORD),
                ("th32OwnerProcessID", wintypes.DWORD),
                ("tpBasePri", wintypes.LONG),
                ("tpDeltaPri", wintypes.LONG),
                ("dwFlags", wintypes.DWORD),
            ]

        self.kernel32.CreateToolhelp32Snapshot.argtypes = [wintypes.DWORD, wintypes.DWORD]
        self.kernel32.CreateToolhelp32Snapshot.restype = wintypes.HANDLE
        self.kernel32.Thread32First.argtypes = [wintypes.HANDLE, ctypes.POINTER(ThreadEntry32)]
        self.kernel32.Thread32First.restype = wintypes.BOOL
        self.kernel32.Thread32Next.argtypes = [wintypes.HANDLE, ctypes.POINTER(ThreadEntry32)]
        self.kernel32.Thread32Next.restype = wintypes.BOOL
        self.kernel32.OpenThread.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        self.kernel32.OpenThread.restype = wintypes.HANDLE
        self.kernel32.ResumeThread.argtypes = [wintypes.HANDLE]
        self.kernel32.ResumeThread.restype = wintypes.DWORD
        snapshot = self.kernel32.CreateToolhelp32Snapshot(0x00000004, 0)
        if not snapshot or snapshot == ctypes.c_void_p(-1).value:
            raise ctypes.WinError(ctypes.get_last_error())
        try:
            entry = ThreadEntry32()
            entry.dwSize = ctypes.sizeof(entry)
            found = self.kernel32.Thread32First(snapshot, ctypes.byref(entry))
            while found:
                if entry.th32OwnerProcessID == process_id:
                    thread = self.kernel32.OpenThread(0x0002, False, entry.th32ThreadID)
                    if not thread:
                        raise ctypes.WinError(ctypes.get_last_error())
                    try:
                        if self.kernel32.ResumeThread(thread) == 0xFFFFFFFF:
                            raise ctypes.WinError(ctypes.get_last_error())
                        return
                    finally:
                        self.kernel32.CloseHandle(thread)
                found = self.kernel32.Thread32Next(snapshot, ctypes.byref(entry))
            raise OSError("Could not resume the analysis process.")
        finally:
            self.kernel32.CloseHandle(snapshot)

    def terminate(self):
        if not self.closed and not self.kernel32.TerminateJobObject(self.handle, 1):
            raise ctypes.WinError(ctypes.get_last_error())

    def wait(self, timeout_ms):
        self.kernel32.WaitForSingleObject.argtypes = [wintypes.HANDLE, wintypes.DWORD]
        self.kernel32.WaitForSingleObject.restype = wintypes.DWORD
        result = self.kernel32.WaitForSingleObject(self.handle, timeout_ms)
        if result == 0:
            return True
        if result == 0x00000102:
            return False
        raise ctypes.WinError(ctypes.get_last_error())

    def close(self):
        if not self.closed:
            try:
                self.terminate()
            except OSError as error:
                log("analysis process tree cleanup failed: %s" % error)
            self.closed = True
            if not self.kernel32.CloseHandle(self.handle):
                log("could not close analysis process job: %s" % ctypes.WinError(ctypes.get_last_error()))


def _start_analysis_process(args):
    # Do not let yt-dlp share the backend stdin pipe used to detect app shutdown.
    if os.name != "nt":
        return subprocess.Popen(
            args, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
            encoding="utf-8", errors="replace", env=ENV, creationflags=NOWIN,
        ), None

    job = _WindowsProcessJob()
    process = None
    try:
        # Assign the suspended process before it can create descendants.
        process = subprocess.Popen(
            args, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
            encoding="utf-8", errors="replace", env=ENV,
            creationflags=NOWIN | CREATE_SUSPENDED,
        )
        job.assign(process)
        job.resume(process.pid)
        return process, job
    except Exception:
        try:
            job.terminate()
        except OSError as error:
            log("analysis process startup cleanup failed: %s" % error)
        job.close()
        if process is not None:
            try:
                process.kill()
            except OSError:
                pass
        raise


_ver_cache = {}
_VERSION_LOCK = threading.Lock()
_ANALYSIS_LOCK = threading.Lock()
_ANALYSIS_PROCESSES = {}
_ANALYSIS_JOBS = {}
_CANCELLED_ANALYSES = {}

def tool_status():
    with _VERSION_LOCK:
        out = {}
        for name, flag in (("yt-dlp", "--version"), ("ffmpeg", "-version"), ("deno", "--version")):
            p = tool(name)
            if not p:
                out[name] = None
                continue
            try:
                if name not in _ver_cache:
                    _ver_cache[name] = run_tool([p, flag], 15).stdout.strip().splitlines()[0]
                out[name] = _ver_cache[name]
            except Exception:
                out[name] = "installed (version unknown)"
        return out


# ---------------------------------------------------------------- settings
def default_outdir():
    return os.path.join(os.path.expanduser("~"), "Downloads", "YouTube")

DEFAULTS = {"theme": "dark", "outdir": "", "mode": "combined", "quality": "highest",
            "template": "%(title)s [%(id)s].%(ext)s", "max_concurrent": 2, "temp_dir": "",
            "audio_convert": "none", "container": "auto", "playlist_numbering": False}

def load_settings():
    s = dict(DEFAULTS)
    try:
        with open(SETTINGS_FILE, encoding="utf-8") as f:
            s.update({k: v for k, v in json.load(f).items() if k in DEFAULTS})
    except Exception:
        pass
    if not isinstance(s["playlist_numbering"], bool): s["playlist_numbering"] = False
    if not s["outdir"]: s["outdir"] = default_outdir()
    return s

SETTINGS = load_settings()

def save_settings(patch=None, reset=False):
    global SETTINGS
    with LOCK:
        if reset:
            SETTINGS = dict(DEFAULTS); SETTINGS["outdir"] = default_outdir()
        for k, v in (patch or {}).items():
            if k not in DEFAULTS: continue
            if k == "max_concurrent": v = max(1, min(4, int(v)))
            elif k == "theme" and v not in ("system", "light", "dark"): continue
            elif k == "mode" and v not in ("combined", "video", "audio"): continue
            elif k == "template" and (not v or re.search(r"[\\/]|\.\.", v)): continue
            elif k == "container" and v not in ("auto", "mkv"): continue
            elif k == "audio_convert" and v not in ("none", "mp3"): continue
            elif k == "playlist_numbering" and not isinstance(v, bool): continue
            SETTINGS[k] = v
        with open(SETTINGS_FILE, "w", encoding="utf-8") as f:
            json.dump(SETTINGS, f, indent=2)
    return SETTINGS


# ---------------------------------------------------------------- URL + errors
HOSTS = {"youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com", "youtu.be", "www.youtu.be"}
ID_RE = re.compile(r"^[A-Za-z0-9_-]{11}$")
PLAYLIST_RE = re.compile(r"^[A-Za-z0-9_-]+$")

def normalize_playlist(url):
    url = (url or "").strip()
    if not url: return None
    if "://" not in url: url = "https://" + url
    u = urlparse(url)
    host = (u.hostname or "").lower()
    if u.scheme not in ("http", "https") or host not in HOSTS: return None
    playlist_id = (parse_qs(u.query).get("list") or [None])[0]
    if not playlist_id: return None
    if not PLAYLIST_RE.match(playlist_id):
        raise UserError("That doesn't look like a valid YouTube playlist link.")
    return playlist_id, "https://www.youtube.com/playlist?list=" + playlist_id

def normalize(url):
    url = (url or "").strip()
    if not url: raise UserError("Paste a YouTube link first.")
    if "://" not in url: url = "https://" + url
    u = urlparse(url)
    host = (u.hostname or "").lower()
    if u.scheme not in ("http", "https") or host not in HOSTS:
        raise UserError("Only YouTube links are supported (youtube.com, youtu.be, Shorts).")
    parts = [p for p in u.path.split("/") if p]
    vid = None
    if host.endswith("youtu.be"):
        vid = parts[0] if parts else None
    elif parts:
        if parts[0] == "watch": vid = (parse_qs(u.query).get("v") or [None])[0]
        elif parts[0] in ("shorts", "live", "embed", "v") and len(parts) > 1: vid = parts[1]
    if not vid or not ID_RE.match(vid):
        raise UserError("That doesn't look like a single video link.")
    return vid, "https://www.youtube.com/watch?v=" + vid

ERR = [
    (r"Private video", "This video is private."),
    (r"confirm your age|age-restricted|age restricted", "This video is age-restricted and needs a signed-in account. This app doesn't use logins."),
    (r"not a bot|Sign in", "YouTube is asking for sign-in. Update yt-dlp in Settings, wait a while, or try another network."),
    (r"members-only|Join this channel", "This video is for channel members only."),
    (r"not available in your country|blocked it in your country|geo", "This video is blocked in your region."),
    (r"live event will begin|Premieres in", "This live stream or premiere hasn't started yet."),
    (r"Video unavailable|has been removed|removed by the uploader|account associated|does not exist", "This video is unavailable or has been removed."),
    (r"429|Too Many Requests", "YouTube is rate limiting requests. Wait a few minutes, then retry."),
    (r"No space left|Errno 28|not enough disk", "Not enough disk space in the save folder."),
    (r"Permission denied|Errno 13|Access is denied", "Windows denied access to the save folder. Pick another folder."),
    (r"ffmpeg|ffprobe|Postprocessing", "FFmpeg failed or is missing. Restart the app and check your connection."),
    (r"Requested format is not available", "That format is no longer offered. Analyze the video again."),
    (r"timed out|getaddrinfo|Connection reset|Temporary failure|Network is unreachable|URLError|Unable to download", "Network problem. Check your connection, then retry."),
    (r"Unsupported URL", "This link isn't supported."),
]

def friendly(text):
    for pat, msg in ERR:
        if re.search(pat, text or "", re.I): return msg
    return "yt-dlp couldn't finish. Open the details to see why. Updating yt-dlp in Settings often fixes this."


# ---------------------------------------------------------------- analyze
CACHE = {}
CACHE_TTL = 600
PLAYLISTS = {}

def fam(vc):
    v = (vc or "").lower()
    if v.startswith("av01"): return "av1"
    if v.startswith(("vp9", "vp09")): return "vp9"
    if v.startswith(("avc", "h264")): return "h264"
    if v.startswith(("hev", "hvc", "h265")): return "hevc"
    return v.split(".")[0] or "?"

FAMNAME = {"av1": "AV1", "vp9": "VP9", "h264": "H.264", "hevc": "HEVC"}
FAMRANK = {"av1": 0, "vp9": 1, "hevc": 2, "h264": 3}
def aname(ac):
    a = (ac or "").lower()
    return "AAC" if a.startswith("mp4a") else "Opus" if a.startswith("opus") else a.split(".")[0].upper() or "?"

def res_label(h):
    return {4320: "8K", 2160: "4K", 1440: "2K", 1080: "Full HD", 720: "HD"}.get(h, "")

def fsize(f):
    s = f.get("filesize")
    if s: return s, False
    s = f.get("filesize_approx")
    return (s, True) if s else (None, False)

def vdetail(f):
    bits = [FAMNAME.get(fam(f.get("vcodec")), fam(f.get("vcodec")))]
    if f.get("fps"): bits.append("%d fps" % round(f["fps"]))
    if (f.get("dynamic_range") or "SDR") != "SDR": bits.append("HDR")
    return ", ".join(bits)

def build_formats(info):
    vids, auds, prog = [], [], []
    for f in info.get("formats") or []:
        if f.get("ext") == "mhtml" or "storyboard" in str(f.get("format_note", "")).lower(): continue
        if "m3u8" in str(f.get("protocol", "")): continue
        vc, ac = f.get("vcodec") or "none", f.get("acodec") or "none"
        if vc != "none" and ac == "none": vids.append(f)
        elif ac != "none" and vc == "none": auds.append(f)
        elif vc != "none": prog.append(f)

    def akey(a): return (0 if "drc" in a["format_id"] else 1, a.get("language_preference") or 0, a.get("abr") or a.get("tbr") or 0)
    auds_sorted = sorted(auds, key=akey, reverse=True)

    def pick_audio(family):
        want = ("m4a", "mp4") if family in ("h264", "av1", "hevc") else ("webm",)
        for a in auds_sorted:
            if a.get("ext") in want: return a, ("mp4" if want[0] == "m4a" else "webm")
        return (auds_sorted[0], "mkv") if auds_sorted else (None, None)

    best = {}
    for f in vids:
        key = (f.get("height") or 0, fam(f.get("vcodec")), (f.get("dynamic_range") or "SDR") != "SDR")
        if key not in best or (f.get("tbr") or 0) > (best[key].get("tbr") or 0): best[key] = f

    combined = []
    for (h, family, _), v in best.items():
        a, ext = pick_audio(family)
        if not a: continue
        vs, va = fsize(v); as_, aa = fsize(a)
        combined.append({
            "mode": "combined", "format": v["format_id"] + "+" + a["format_id"], "ext": ext, "height": h,
            "title": "%dp" % h, "tag": res_label(h), "detail": vdetail(v),
            "audio": (aname(a.get("acodec")) + ((" %d kbps" % round(a["abr"])) if a.get("abr") else "")),
            "size": (vs + as_) if vs and as_ else None, "approx": bool(va or aa or vs is None),
            "hint": "Newer devices only" if family == "av1" else "",
            "_rank": FAMRANK.get(family, 9), "_tbr": v.get("tbr") or 0})
    if not combined:
        for f in prog:
            s, ap = fsize(f); h = f.get("height") or 0
            combined.append({"mode": "combined", "format": f["format_id"], "ext": f.get("ext", "mp4"), "height": h,
                             "title": "%dp" % h, "tag": res_label(h), "detail": vdetail(f), "audio": aname(f.get("acodec")),
                             "size": s, "approx": ap, "hint": "", "_rank": 5, "_tbr": f.get("tbr") or 0})
    combined.sort(key=lambda r: (-r["height"], r["_rank"], -r["_tbr"]))

    video = []
    for f in vids:
        s, ap = fsize(f); h = f.get("height") or 0
        video.append({"mode": "video", "format": f["format_id"], "ext": f.get("ext", "mp4"), "height": h,
                      "title": "%dp" % h, "tag": res_label(h), "detail": vdetail(f), "audio": "",
                      "size": s, "approx": ap, "hint": "Newer devices only" if fam(f.get("vcodec")) == "av1" else "",
                      "_rank": FAMRANK.get(fam(f.get("vcodec")), 9), "_tbr": f.get("tbr") or 0})
    video.sort(key=lambda r: (-r["height"], r["_rank"], -r["_tbr"]))

    audio = []
    for a in auds_sorted:
        if "drc" in a["format_id"]: continue
        s, ap = fsize(a)
        br = a.get("abr") or a.get("tbr") or 0
        audio.append({"mode": "audio", "format": a["format_id"], "ext": a.get("ext", "m4a"), "height": 0,
                      "title": ("%d kbps" % round(br)) if br else "Audio", "tag": a.get("language") or "",
                      "detail": aname(a.get("acodec")), "audio": "", "size": s, "approx": ap, "hint": ""})
    for lst in (combined, video, audio):
        for r in lst: r.pop("_rank", None); r.pop("_tbr", None)
    return {"combined": combined, "video": video, "audio": audio}

def cancel_analysis(request_id):
    if not isinstance(request_id, str) or not re.match(r"^[A-Fa-f0-9]{32}$", request_id):
        raise UserError("That analysis request cannot be cancelled.")
    now = time.monotonic()
    with _ANALYSIS_LOCK:
        for key, requested_at in list(_CANCELLED_ANALYSES.items()):
            if now - requested_at > 300:
                _CANCELLED_ANALYSES.pop(key, None)
        if len(_CANCELLED_ANALYSES) >= 256:
            oldest = min(_CANCELLED_ANALYSES, key=_CANCELLED_ANALYSES.get)
            _CANCELLED_ANALYSES.pop(oldest, None)
        _CANCELLED_ANALYSES[request_id] = now
        process = _ANALYSIS_PROCESSES.get(request_id)
        job = _ANALYSIS_JOBS.get(request_id)
    if process:
        _kill_analysis_process(process, job)
    return {"ok": True}


def _kill_analysis_process(process, job=None):
    if job:
        try:
            job.terminate()
            if not job.wait(5000):
                log("analysis process tree did not exit within five seconds")
        except OSError as error:
            log("analysis process tree stop failed: %s" % error)
    try:
        if process.poll() is None:
            process.kill()
    except OSError as error:
        log("analysis process stop raced with process exit: %s" % error)


def run_analysis_tool(args, timeout, request_id):
    if request_id is None:
        return run_tool(args, timeout)
    process, job = _start_analysis_process(args)
    with _ANALYSIS_LOCK:
        _ANALYSIS_PROCESSES[request_id] = process
        if job:
            _ANALYSIS_JOBS[request_id] = job
        cancelled = request_id in _CANCELLED_ANALYSES
    if cancelled:
        _kill_analysis_process(process, job)
    try:
        stdout, stderr = process.communicate(timeout=timeout)
    except subprocess.TimeoutExpired:
        _kill_analysis_process(process, job)
        try:
            process.communicate(timeout=5)
        except subprocess.TimeoutExpired:
            log("analysis process did not exit after its process tree was stopped")
            if job:
                job.close()
            try:
                process.communicate(timeout=5)
            except subprocess.TimeoutExpired:
                log("analysis output pipes remained open after process cleanup")
        raise
    finally:
        with _ANALYSIS_LOCK:
            _ANALYSIS_PROCESSES.pop(request_id, None)
            _ANALYSIS_JOBS.pop(request_id, None)
            cancelled = request_id in _CANCELLED_ANALYSES
            _CANCELLED_ANALYSES.pop(request_id, None)
        if job:
            job.close()
    if cancelled:
        raise UserError("Analysis cancelled.")
    return subprocess.CompletedProcess(args, process.returncode, stdout, stderr)


def analyze(url, request_id=None):
    playlist = normalize_playlist(url)
    if playlist:
        return analyze_playlist(*playlist, request_id=request_id)
    vid, canon = normalize(url)
    hit = CACHE.get(vid)
    if hit and time.time() - hit[0] < CACHE_TTL:
        return hit[1]
    yt = tool("yt-dlp")
    if not yt: raise UserError("Required tools are still being set up. Wait a moment and retry.")
    try:
        r = run_analysis_tool([
            yt, "-J", "--no-playlist", "--no-warnings", "--encoding", "utf-8",
            "--socket-timeout", "8", "--retries", "0", "--extractor-retries", "0", canon,
        ], 20, request_id)
    except subprocess.TimeoutExpired:
        raise UserError("Timed out while reading the video. Check your connection and try again.")
    if r.returncode != 0:
        log("analyze failed: " + r.stderr[-2000:])
        raise UserError(friendly(r.stderr))
    info = json.loads(r.stdout)
    d = info.get("duration") or 0
    data = {"id": vid, "url": canon, "title": info.get("title") or vid, "channel": info.get("uploader") or info.get("channel") or "",
            "duration": d, "thumb": info.get("thumbnail") or "https://i.ytimg.com/vi/%s/hqdefault.jpg" % vid,
            "formats": build_formats(info)}
    with LOCK:
        if len(CACHE) > 50: CACHE.pop(next(iter(CACHE)))
        CACHE[vid] = (time.time(), data)
    return data

def analyze_playlist(playlist_id, canon, request_id=None):
    yt = tool("yt-dlp")
    if not yt: raise UserError("Required tools are still being set up. Wait a moment and retry.")
    try:
        r = run_analysis_tool([
            yt, "-J", "--flat-playlist", "--no-warnings", "--encoding", "utf-8",
            "--socket-timeout", "8", "--retries", "0", "--extractor-retries", "0", canon,
        ], 60, request_id)
    except subprocess.TimeoutExpired:
        raise UserError("Timed out while reading the playlist. Check your connection and try again.")
    if r.returncode != 0:
        log("playlist analyze failed: " + r.stderr[-2000:])
        raise UserError(friendly(r.stderr))
    try:
        info = json.loads(r.stdout)
    except ValueError:
        log("playlist analyze returned invalid JSON")
        raise UserError("Couldn't read the playlist response. Update yt-dlp in Settings, then retry.")
    if not isinstance(info, dict):
        raise UserError("Couldn't read the playlist response. Update yt-dlp in Settings, then retry.")
    entries = []
    for entry in info.get("entries") or []:
        if not isinstance(entry, dict): continue
        vid = str(entry.get("id") or "")
        if ID_RE.match(vid):
            entries.append({"id": vid, "title": str(entry.get("title") or vid)[:200]})
    if not entries:
        raise UserError("This playlist contains no available videos.")

    video = analyze("https://www.youtube.com/watch?v=" + entries[0]["id"], request_id=request_id)
    key = uuid.uuid4().hex
    with LOCK:
        if len(PLAYLISTS) >= 20: PLAYLISTS.pop(next(iter(PLAYLISTS)))
        PLAYLISTS[key] = (time.time(), entries)
    thumbnails = info.get("thumbnails") or []
    thumb = thumbnails[-1].get("url") if thumbnails and isinstance(thumbnails[-1], dict) else ""
    data = dict(video)
    data.update({
        "title": str(info.get("title") or "YouTube playlist")[:200],
        "thumb": thumb or video["thumb"],
        "playlist": {"id": key, "count": len(entries)},
    })
    return data


# ---------------------------------------------------------------- jobs
JOBS, ORDER = {}, []
FMT_RE = re.compile(r"^[A-Za-z0-9_.\-+]+$")
SELECTOR_RE = re.compile(r"^[A-Za-z0-9_.+\-*/\[\]=<>]+$")

def ensure_dir(path):
    if not path or not path.strip(): raise UserError("Choose a save folder.")
    path = os.path.abspath(os.path.expanduser(path.strip()))
    try:
        os.makedirs(path, exist_ok=True)
        probe = os.path.join(path, ".ytdl_probe_" + uuid.uuid4().hex[:6])
        open(probe, "w").close(); os.remove(probe)
    except PermissionError:
        raise UserError("Windows denied access to that folder. Pick another one.")
    except OSError as e:
        raise UserError("That folder isn't usable: %s" % (e.strerror or e))
    return path

def create_job(spec):
    vid, canon = normalize(spec.get("url"))
    mode = spec.get("mode")
    fmt = spec.get("format") or ""
    ext = spec.get("ext") or ""
    if mode not in ("combined", "video", "audio") or not (FMT_RE.match(fmt) or SELECTOR_RE.match(fmt)) or ext not in ("mp4", "webm", "mkv", "m4a", ""):
        raise UserError("Invalid download request.")
    playlist_index = spec.get("playlist_index")
    if playlist_index is not None:
        try:
            playlist_index = int(playlist_index)
        except (TypeError, ValueError):
            raise UserError("Invalid playlist sequence number.")
        if playlist_index < 1:
            raise UserError("Invalid playlist sequence number.")
    outdir = ensure_dir(spec.get("outdir"))
    size = spec.get("size") or 0
    try:
        free = shutil.disk_usage(outdir).free
        if size and free < size * 1.15: raise UserError("Not enough free disk space in that folder.")
    except OSError:
        pass
    if mode == "combined" and SETTINGS["container"] == "mkv": ext = "mkv"
    jid = uuid.uuid4().hex[:10]
    job = {"id": jid, "url": canon, "title": str(spec.get("title") or vid)[:200], "label": str(spec.get("label") or "")[:80],
           "mode": mode, "format": fmt, "ext": ext, "outdir": outdir, "expected": int(size or 0), "status": "queued",
           "percent": 0, "speed": 0, "eta": None, "done": 0, "total": int(size or 0), "path": "", "error": "", "log": [],
           "_cancel": False, "_proc": None, "_playlist": bool(spec.get("_playlist")),
           "_playlist_index": playlist_index}
    with LOCK:
        JOBS[jid] = job; ORDER.append(jid)
    save_settings({"outdir": outdir})
    return jid

def create_playlist_jobs(spec):
    key = str(spec.get("playlist_id") or "")
    with LOCK:
        saved = PLAYLISTS.get(key)
        if not saved or time.time() - saved[0] > 3600:
            PLAYLISTS.pop(key, None)
            raise UserError("That playlist analysis has expired. Analyze the playlist again.")
        entries = list(saved[1])
    mode = spec.get("mode")
    if mode not in ("combined", "video", "audio"):
        raise UserError("Invalid download request.")
    try:
        height = int(spec.get("height") or 0)
    except (TypeError, ValueError):
        raise UserError("Choose a valid video quality.")
    if mode != "audio" and not 1 <= height <= 4320:
        raise UserError("Choose a valid video quality.")
    ext = spec.get("ext") or ""
    if ext not in ("mp4", "webm", "mkv", "m4a", ""):
        raise UserError("Invalid download request.")
    numbering = spec.get("numbering", SETTINGS["playlist_numbering"])
    if not isinstance(numbering, bool):
        raise UserError("Invalid playlist numbering setting.")
    if mode == "combined":
        fmt = "bestvideo[height<=%d]+bestaudio/best[height<=%d]" % (height, height)
    elif mode == "video":
        fmt = "bestvideo[height<=%d]" % height
    else:
        fmt = "bestaudio"
    outdir = spec.get("outdir")
    ids = []
    for index, entry in enumerate(entries, 1):
        label = "Playlist %d/%d - %s" % (index, len(entries), mode.title())
        ids.append(create_job({
            "url": "https://www.youtube.com/watch?v=" + entry["id"],
            "mode": mode, "format": fmt, "ext": ext, "title": entry["title"],
            "label": label, "outdir": outdir, "_playlist": True,
            "playlist_index": index if numbering else None,
        }))
    return ids

def public(j):
    d = {k: v for k, v in j.items() if not k.startswith("_")}
    if j["status"] != "error": d["log"] = []
    else: d["log"] = j["log"][-80:]
    return d

def kill_tree(proc):
    try:
        if os.name == "nt":
            subprocess.run(["taskkill", "/F", "/T", "/PID", str(proc.pid)], capture_output=True, creationflags=NOWIN)
        else:
            proc.kill()
    except Exception as e:
        log("kill failed: %s" % e)

def num(s):
    try: return float(s)
    except Exception: return 0.0

def build_args(j, tmp):
    yt = tool("yt-dlp")
    if not yt: raise UserError("Required tools are still being set up. Wait a moment and retry.")
    ff = tool("ffmpeg")
    output_template = SETTINGS["template"]
    if j.get("_playlist_index") is not None:
        output_template = "%d. %s" % (j["_playlist_index"], output_template)
    args = [yt, "--no-playlist", "--no-warnings", "--no-quiet", "--progress", "--newline", "--no-colors",
            "--encoding", "utf-8", "--windows-filenames", "--concurrent-fragments", "4",
            "--retries", "10", "--fragment-retries", "10",
            "-P", "home:" + j["outdir"], "-P", "temp:" + tmp, "-o", output_template, "-f", j["format"],
            "--progress-template", "download:PROG|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s",
            "--print", "after_move:FINAL|%(filepath)s"]
    if ff: args += ["--ffmpeg-location", os.path.dirname(ff)]
    if j["mode"] == "combined" and j["ext"]: args += ["--merge-output-format", j["ext"]]
    if j.get("_playlist") and j["mode"] in ("combined", "video") and j["ext"]:
        args += ["--remux-video", j["ext"]]
    if j["mode"] == "audio" and SETTINGS["audio_convert"] == "mp3": args += ["-x", "--audio-format", "mp3", "--audio-quality", "0"]
    return args + [j["url"]]

def run_job(j):
    base_tmp = SETTINGS["temp_dir"] or os.path.join(DATA_DIR, "tmp")
    tmp = os.path.join(base_tmp, j["id"])
    try:
        os.makedirs(tmp, exist_ok=True)
        args = build_args(j, tmp)
        log("start %s: %s" % (j["id"], " ".join(args)))
        proc = subprocess.Popen(args, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8",
                                errors="replace", bufsize=1, env=ENV, creationflags=NOWIN)
        j["_proc"] = proc
        j["status"] = "downloading"
        base, cur_total, streams, speed = 0, 0, 0, 0
        for line in proc.stdout:
            line = line.rstrip()
            if not line: continue
            j["log"].append(line)
            if len(j["log"]) > 400: del j["log"][:100]
            if line.startswith("PROG|"):
                p = line.split("|")
                if len(p) < 6: continue
                dl, tot = num(p[1]), num(p[2]) or num(p[3])
                if tot: cur_total = tot
                spd = num(p[4]); speed = spd or speed
                done = base + dl
                total = j["expected"] or (base + cur_total)
                if total < done: total = done
                j["done"], j["total"], j["speed"] = int(done), int(total), spd
                j["percent"] = min(99.0, done / total * 100) if total else 0
                if spd and total: j["eta"] = int(max(0, (total - done) / spd))
                else: j["eta"] = int(num(p[5])) if num(p[5]) else None
            elif line.startswith("[download] Destination:"):
                if streams: base += cur_total
                streams += 1; cur_total = 0
            elif line.startswith(("[Merger]", "[ExtractAudio]", "[VideoRemuxer]", "[FixupM4a]", "[FixupM3u8]")):
                j["status"] = "merging"; j["speed"] = 0; j["eta"] = None; j["percent"] = 99
            elif line.startswith("FINAL|"):
                j["path"] = line[6:].strip()
        proc.wait()
        if j["_cancel"]:
            j["status"] = "cancelled"
        elif proc.returncode == 0 and j["path"] and os.path.exists(j["path"]):
            j.update(status="done", percent=100, speed=0, eta=0)
        else:
            text = "\n".join(l for l in j["log"] if "ERROR" in l) or "\n".join(j["log"][-15:])
            j["status"], j["error"] = "error", friendly(text)
            log("job %s failed: %s" % (j["id"], text[-1500:]))
    except UserError as e:
        j["status"], j["error"] = "error", str(e)
    except Exception as e:
        log("job crash: %r" % e)
        j["status"], j["error"] = ("cancelled", "") if j["_cancel"] else ("error", "Unexpected error: %s" % e)
    finally:
        j["_proc"] = None
        shutil.rmtree(tmp, ignore_errors=True)

def scheduler():
    while True:
        time.sleep(0.4)
        with LOCK:
            running = sum(1 for j in JOBS.values() if j["status"] in ("starting", "downloading", "merging"))
            for jid in ORDER:
                j = JOBS[jid]
                if j["status"] == "queued" and running < SETTINGS["max_concurrent"]:
                    j["status"] = "starting"; running += 1
                    threading.Thread(target=run_job, args=(j,), daemon=True).start()

def job_action(act, jid=None):
    with LOCK:
        if act == "clear":
            for k in [k for k, j in JOBS.items() if j["status"] in ("done", "error", "cancelled")]:
                JOBS.pop(k); ORDER.remove(k)
            return
        j = JOBS.get(jid)
        if not j: raise UserError("That download no longer exists.")
        if act == "cancel":
            if j["status"] == "queued": j["status"] = "cancelled"
            elif j["status"] in ("starting", "downloading", "merging"):
                j["_cancel"] = True
                if j["_proc"]: kill_tree(j["_proc"])
        elif act == "remove":
            if j["status"] in ("starting", "downloading", "merging"): raise UserError("Cancel the download first.")
            JOBS.pop(jid); ORDER.remove(jid)
        elif act == "retry":
            if j["status"] in ("error", "cancelled"):
                j.update(status="queued", percent=0, speed=0, eta=None, done=0, error="", log=[], path="", _cancel=False)


# ---------------------------------------------------------------- OS helpers
def browse_folder(start):
    if os.name != "nt": raise UserError("Folder picker is only available on Windows. Type the path instead.")
    ps = ("Add-Type -AssemblyName System.Windows.Forms;$d=New-Object System.Windows.Forms.FolderBrowserDialog;"
          "$d.Description='Choose where to save downloads';$d.ShowNewFolderButton=$true;"
          "if($env:YT_START -and (Test-Path $env:YT_START)){$d.SelectedPath=$env:YT_START};"
          "$f=New-Object System.Windows.Forms.Form;$f.TopMost=$true;"
          "if($d.ShowDialog($f) -eq 'OK'){[Console]::Out.Write($d.SelectedPath)}")
    r = subprocess.run(["powershell", "-NoProfile", "-STA", "-Command", ps], capture_output=True, text=True,
                       env=dict(ENV, YT_START=start or ""), creationflags=NOWIN, encoding="utf-8", errors="replace")
    return r.stdout.strip()

def open_path(path, reveal):
    if not path or not os.path.exists(path): raise UserError("That file no longer exists.")
    if os.name == "nt":
        if reveal: subprocess.Popen(["explorer", "/select,", os.path.normpath(path)])
        else: os.startfile(path)
    else:
        subprocess.Popen(["xdg-open", os.path.dirname(path) if reveal else path])


# ---------------------------------------------------------------- HTTP
TOKEN = secrets.token_urlsafe(24)
PORT = [0]
SHUTDOWN_REQUESTED = threading.Event()

class Handler(BaseHTTPRequestHandler):
    server_version = "ytdl"
    def log_message(self, *a): pass

    def _json(self, obj, code=200):
        b = json.dumps(obj).encode()
        self.send_response(code); self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(b))); self.send_header("Cache-Control", "no-store"); self.end_headers()
        self.wfile.write(b)

    def _host_ok(self):
        return (self.headers.get("Host") or "") in ("127.0.0.1:%d" % PORT[0], "localhost:%d" % PORT[0])

    def do_GET(self):
        if not self._host_ok(): return self._json({"error": "bad host"}, 403)
        path = urlparse(self.path).path
        self.route("GET", path, {})

    def do_POST(self):
        if not self._host_ok(): return self._json({"error": "bad host"}, 403)
        n = int(self.headers.get("Content-Length") or 0)
        try: body = json.loads(self.rfile.read(n) or b"{}")
        except Exception: return self._json({"error": "Bad request"}, 400)
        self.route("POST", urlparse(self.path).path, body)

    def route(self, method, path, b):
        if self.headers.get("X-Token") != TOKEN: return self._json({"error": "Unauthorized"}, 403)
        try:
            if path == "/api/ping": return self._json({"ok": True})
            if path == "/api/quit" and method == "POST":
                SHUTDOWN_REQUESTED.set()
                return self._json({"ok": True}, 202)
            if path == "/api/setup":
                return self._json(setup_status())
            if path == "/api/setup/retry" and method == "POST":
                start_setup(); return self._json({"ok": True}, 202)
            if path == "/api/state":
                with LOCK: jobs = [public(JOBS[i]) for i in ORDER]
                return self._json({"jobs": jobs})
            if path == "/api/settings":
                return self._json(save_settings(b) if method == "POST" else SETTINGS)
            if path == "/api/settings/reset": return self._json(save_settings(reset=True))
            if path == "/api/analyze":
                request_id = b.get("request_id")
                if request_id is not None and (
                    not isinstance(request_id, str) or not re.match(r"^[A-Fa-f0-9]{32}$", request_id)
                ):
                    raise UserError("Invalid analysis request ID.")
                return self._json(analyze(b.get("url"), request_id))
            if path == "/api/analyze/cancel" and method == "POST":
                return self._json(cancel_analysis(b.get("request_id")))
            if path == "/api/download": return self._json({"id": create_job(b)})
            if path == "/api/playlist-download": return self._json({"count": len(create_playlist_jobs(b))})
            if path == "/api/job": job_action(b.get("action"), b.get("id")); return self._json({"ok": True})
            if path == "/api/browse": return self._json({"path": browse_folder(b.get("start"))})
            if path == "/api/open":
                with LOCK: j = JOBS.get(b.get("id"))
                if not j: raise UserError("That download no longer exists.")
                open_path(j["path"], b.get("reveal")); return self._json({"ok": True})
            if path == "/api/status": return self._json({"tools": tool_status(), "data_dir": DATA_DIR, "cache": len(CACHE)})
            if path == "/api/cache/clear": CACHE.clear(); return self._json({"ok": True})
            if path == "/api/update":
                yt = tool("yt-dlp")
                if not yt: raise UserError("Required tools are not ready yet.")
                r = run_tool([yt, "-U"], 180); _ver_cache.pop("yt-dlp", None)
                return self._json({"output": (r.stdout + r.stderr).strip()[-600:]})
            if path == "/api/logs/open":
                if os.name == "nt": os.startfile(DATA_DIR)
                return self._json({"ok": True})
            self._json({"error": "Not found"}, 404)
        except UserError as e:
            self._json({"error": str(e)}, 400)
        except Exception as e:
            log("api error %s: %r" % (path, e)); self._json({"error": "Unexpected error: %s" % e}, 500)


def has_background_work():
    setup_active = SETUP_THREAD is not None and SETUP_THREAD.is_alive()
    with LOCK:
        downloads_active = any(
            job["status"] in ("queued", "starting", "downloading", "merging")
            for job in JOBS.values()
        )
    with _ANALYSIS_LOCK:
        analysis_active = bool(_ANALYSIS_PROCESSES)
    return setup_active or downloads_active or analysis_active


def stop_backend_when_idle(server):
    SHUTDOWN_REQUESTED.wait()
    while has_background_work():
        time.sleep(.5)
    server.shutdown()

def stop_backend_when_parent_closes():
    try:
        sys.stdin.readline()
    except Exception as error:
        log("backend parent monitor failed: %r" % error)
    SHUTDOWN_REQUESTED.set()


def serve_backend(port, token):
    global TOKEN
    if not isinstance(port, int) or not 1 <= port <= 65535:
        raise ValueError("The desktop app supplied an invalid local port.")
    if not isinstance(token, str) or len(token) < 32 or not re.match(r"^[A-Za-z0-9_-]+$", token):
        raise ValueError("The desktop app supplied an invalid local session token.")
    PORT[0] = port
    TOKEN = token
    SHUTDOWN_REQUESTED.clear()
    srv = ThreadingHTTPServer(("127.0.0.1", PORT[0]), Handler)
    threading.Thread(target=scheduler, daemon=True).start()
    start_setup()
    threading.Thread(target=stop_backend_when_idle, args=(srv,), daemon=True).start()
    threading.Thread(target=stop_backend_when_parent_closes, daemon=True).start()
    log("native desktop backend started on 127.0.0.1:%d" % PORT[0])
    try:
        srv.serve_forever()
    finally:
        srv.server_close()
        log("native desktop backend stopped")
    return 0


# ---------------------------------------------------------------- CLI
def cli(argv):
    def opt(name, default=None):
        return argv[argv.index(name) + 1] if name in argv else default
    cmd, url = argv[0], argv[1] if len(argv) > 1 else ""
    try:
        data = analyze(url)
    except UserError as e:
        print("Error:", e); return 1
    print(data["title"])
    if cmd == "list":
        for m in ("combined", "video", "audio"):
            print("\n[%s]" % m)
            for r in data["formats"][m]:
                sz = "-" if not r["size"] else "%s%.0f MB" % ("~" if r["approx"] else "", r["size"] / 1e6)
                print("  %-9s %-9s %-16s %-5s %s" % (r["title"], r["tag"], r["detail"], r["ext"], sz))
        return 0
    mode = opt("--mode", "combined")
    rows = data["formats"].get({"combined": "combined", "video": "video", "audio": "audio"}.get(mode, "combined"), [])
    h = int(opt("--height", 99999))
    rows = [r for r in rows if mode == "audio" or r["height"] <= h]
    if not rows: print("No matching format."); return 1
    r = rows[0]
    try:
        jid = create_job({"url": url, "mode": r["mode"], "format": r["format"], "ext": r["ext"], "title": data["title"],
                          "label": r["title"], "size": r["size"] or 0, "outdir": opt("--out", SETTINGS["outdir"])})
    except UserError as e:
        print("Error:", e); return 1
    j = JOBS[jid]; j["status"] = "starting"
    t = threading.Thread(target=run_job, args=(j,)); t.start()
    while t.is_alive():
        print("\r%-12s %5.1f%%  %.1f MB/s " % (j["status"], j["percent"], (j["speed"] or 0) / 1e6), end="", flush=True)
        time.sleep(0.5)
    print()
    print("Saved:", j["path"]) if j["status"] == "done" else print("Failed:", j["error"] or j["status"])
    return 0 if j["status"] == "done" else 1


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "--server":
        args = sys.argv[2:]
        try:
            port = int(args[args.index("--port") + 1])
            token = args[args.index("--token") + 1]
        except (ValueError, IndexError):
            print("Usage: YouTubeDownloader.Backend.exe --server --port PORT --token TOKEN", file=sys.stderr)
            return 2
        try:
            return serve_backend(port, token)
        except Exception as e:
            log("backend failed to start: %r" % e)
            print("Backend failed to start:", e, file=sys.stderr)
            return 1
    if len(sys.argv) > 1 and sys.argv[1] in ("list", "get"):
        try:
            install_tools(BIN_DIR, lambda state, message, percent: print("%s: %s (%s%%)" % (state, message, percent)))
        except Exception as e:
            print("Tool setup failed:", e)
            return 1
        return cli(sys.argv[1:])
    print("Launch YT Downloader.exe for the native Windows interface, or use 'list'/'get' for CLI mode.", file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
