# SPDX-License-Identifier: MPL-2.0
"""Use the same external tools as the Windows application."""
import os
from pathlib import Path

folder = Path(os.environ["LOCALAPPDATA"]) / "FRAME" / "FFmpeg" / "9.0.2-essentials"
ff = folder / "ffmpeg.exe"
probe = folder / "ffprobe.exe"
