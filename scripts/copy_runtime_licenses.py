from importlib.metadata import distribution
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
LICENSE_DIR = ROOT / "licenses" / "Python"
PACKAGES = (
    "pywebview",
    "pythonnet",
    "clr_loader",
    "bottle",
    "typing_extensions",
    "cffi",
    "pycparser",
)


def main():
    LICENSE_DIR.mkdir(parents=True, exist_ok=True)
    for package in PACKAGES:
        installed = distribution(package)
        name = installed.metadata["Name"].replace(" ", "-")
        license_files = [
            item for item in installed.files or ()
            if "license" in Path(str(item)).name.lower()
        ]
        if not license_files:
            raise RuntimeError("No license file found for " + package)
        for item in license_files:
            source = Path(installed.locate_file(item))
            destination = LICENSE_DIR / (name + "-" + source.name)
            text = source.read_text(encoding="utf-8")
            normalized = "\n".join(line.rstrip() for line in text.splitlines()).rstrip() + "\n"
            destination.write_text(normalized, encoding="utf-8", newline="\n")
    print("Copied native-window dependency licenses to", LICENSE_DIR)


if __name__ == "__main__":
    main()
