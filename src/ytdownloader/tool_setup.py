import os
import shutil
import tempfile
import urllib.request
import uuid
import zipfile


DOWNLOADS = (
    ("yt-dlp", "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe", 1),
    ("FFmpeg", "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-lgpl.zip", 5),
    ("Deno", "https://github.com/denoland/deno/releases/latest/download/deno-x86_64-pc-windows-msvc.zip", 1),
)


def _download(url, destination, label, progress):
    request = urllib.request.Request(url, headers={"User-Agent": "YTDownloader"})
    partial = destination + "." + uuid.uuid4().hex + ".part"
    try:
        with urllib.request.urlopen(request, timeout=60) as response, open(partial, "wb") as target:
            total = int(response.headers.get("Content-Length") or 0)
            received = 0
            while True:
                chunk = response.read(1024 * 1024)
                if not chunk:
                    break
                target.write(chunk)
                received += len(chunk)
                progress(label, received, total)
        if not received:
            raise RuntimeError("The download was empty.")
        os.replace(partial, destination)
    finally:
        if os.path.exists(partial):
            os.remove(partial)


def _copy_archive_member(archive_path, suffix, destination):
    with zipfile.ZipFile(archive_path) as archive:
        candidates = [name for name in archive.namelist() if name.lower().endswith(suffix.lower())]
        if not candidates:
            raise RuntimeError("The downloaded archive did not contain " + suffix.rsplit("/", 1)[-1] + ".")
        member = min(candidates, key=len)
        partial = destination + "." + uuid.uuid4().hex + ".part"
        try:
            with archive.open(member) as source, open(partial, "wb") as target:
                shutil.copyfileobj(source, target, 1024 * 1024)
            if not os.path.getsize(partial):
                raise RuntimeError("The archive contained an empty " + suffix.rsplit("/", 1)[-1] + ".")
            os.replace(partial, destination)
        finally:
            if os.path.exists(partial):
                os.remove(partial)


def _copy_archive_bin(archive_path, destination_dir):
    with zipfile.ZipFile(archive_path) as archive:
        executables = [
            item.filename
            for item in archive.infolist()
            if item.filename.lower().endswith("/bin/ffmpeg.exe")
        ]
        if not executables:
            raise RuntimeError("The downloaded FFmpeg archive did not contain ffmpeg.exe.")
        prefix = min(executables, key=len).rsplit("/", 1)[0] + "/"
        members = []
        for item in archive.infolist():
            if not item.filename.startswith(prefix):
                continue
            name = item.filename[len(prefix):]
            if name and "/" not in name and "\\" not in name and not item.is_dir():
                members.append((item, name))
        if not any(name.lower() == "ffmpeg.exe" for _, name in members):
            raise RuntimeError("The downloaded FFmpeg archive did not contain ffmpeg.exe.")
        os.makedirs(destination_dir, exist_ok=True)
        for item, name in members:
            destination = os.path.join(destination_dir, name)
            partial = destination + "." + uuid.uuid4().hex + ".part"
            try:
                with archive.open(item) as source, open(partial, "wb") as target:
                    shutil.copyfileobj(source, target, 1024 * 1024)
                if not os.path.getsize(partial):
                    raise RuntimeError("The FFmpeg archive contained an empty " + name + ".")
                os.replace(partial, destination)
            finally:
                if os.path.exists(partial):
                    os.remove(partial)


def _installed(path):
    return os.path.isfile(path) and os.path.getsize(path) > 0


def install_tools(bin_dir, progress):
    os.makedirs(bin_dir, exist_ok=True)
    weights = {name: weight for name, _, weight in DOWNLOADS}
    total_weight = sum(weights.values())
    completed_weight = 0

    def report(name, received=0, size=0):
        ratio = min(1.0, received / size) if size else 0
        percent = int((completed_weight + weights[name] * ratio) * 100 / total_weight)
        detail = "%s: downloading %s" % (name, _format_size(received))
        if size:
            detail += " of %s" % _format_size(size)
        progress("downloading", detail, percent)

    with tempfile.TemporaryDirectory(prefix="ytdl-setup-") as temp_dir:
        for name, url, weight in DOWNLOADS:
            progress("downloading", "Checking " + name, int(completed_weight * 100 / total_weight))
            if name == "yt-dlp":
                target = os.path.join(bin_dir, "yt-dlp.exe")
                if not _installed(target):
                    downloaded = os.path.join(temp_dir, "yt-dlp.exe")
                    _download(url, downloaded, name, report)
                    os.replace(downloaded, target)
            elif name == "FFmpeg":
                ffmpeg = os.path.join(bin_dir, "ffmpeg.exe")
                ffprobe = os.path.join(bin_dir, "ffprobe.exe")
                if not (_installed(ffmpeg) and _installed(ffprobe)):
                    downloaded = os.path.join(temp_dir, "ffmpeg.zip")
                    _download(url, downloaded, name, report)
                    _copy_archive_bin(downloaded, bin_dir)
            else:
                target = os.path.join(bin_dir, "deno.exe")
                if not _installed(target):
                    downloaded = os.path.join(temp_dir, "deno.zip")
                    _download(url, downloaded, name, report)
                    _copy_archive_member(downloaded, "deno.exe", target)
            completed_weight += weight
            progress("downloading", name + " is ready", int(completed_weight * 100 / total_weight))

    progress("ready", "Everything is ready.", 100)


def _format_size(size):
    if size >= 1024 * 1024:
        return "%.1f MB" % (size / (1024 * 1024))
    return "%d KB" % max(1, size // 1024)
