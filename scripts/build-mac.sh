#!/bin/zsh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

if ! command -v tesseract >/dev/null 2>&1 && [[ ! -x /opt/homebrew/bin/tesseract ]]; then
  echo "Warning: tesseract was not found. The built app will still require:"
  echo "  brew install tesseract"
  echo
fi

PYTHON_BIN="${PYTHON_BIN:-}"
if [[ -z "$PYTHON_BIN" ]]; then
  if [[ -x /opt/homebrew/bin/python3 ]]; then
    PYTHON_BIN=/opt/homebrew/bin/python3
  elif [[ -x /usr/local/bin/python3 ]]; then
    PYTHON_BIN=/usr/local/bin/python3
  else
    PYTHON_BIN="$(command -v python3)"
  fi
fi

echo "Building Snippet2Text.app with $PYTHON_BIN ($($PYTHON_BIN --version))"

if [[ "$PYTHON_BIN" == "/usr/bin/python3" ]]; then
  echo "Apple's system Python is awkward for py2app. Install a packagable interpreter first:"
  echo "  brew install python"
  echo "Then re-run this script."
  exit 1
fi

VENV="$ROOT/.venv-mac"
if [[ ! -d "$VENV" ]]; then
  "$PYTHON_BIN" -m venv "$VENV"
fi

# rumps/py2app need the venv's python, not a copied virtualenv binary
source "$VENV/bin/activate"
python -m pip install --upgrade pip setuptools wheel
python -m pip install -r "$ROOT/requirements-mac.txt" py2app

rm -rf "$ROOT/build" "$ROOT/dist"
python "$ROOT/setup_mac.py" py2app

echo
echo "Built: $ROOT/dist/Snippet2Text.app"
echo "Run it with:  open dist/Snippet2Text.app"
echo "Distribute the .app (zip it), and tell users to also run: brew install tesseract"
