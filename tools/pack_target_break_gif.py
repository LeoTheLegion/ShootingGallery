"""Pack the bullseye-break GIF into a 3x3 spritesheet PNG for CoreEssentials.

Source: "Animated Bullseye Target Breaking Apart.gif" (512x341, 9 frames).
The GIF background is a near-neutral radial gradient: bright (255) at the
centre, darkening toward the corners (as low as ~(186,182,177)). The target
itself is strongly saturated / textured (gold, black rings, red, brown), so
every near-neutral pixel belongs to the backdrop. Each frame is flood-filled
from its borders and flood pixels with low channel spread become transparent,
so the sheet keys out cleanly against the game background without leaving a
rectangular slab. Frames are composited on opaque white first (palette
frames may carry disposal quirks). Output:
Content/Sprites/target_break_sheet.png (1536x1023), rows in frame order.
"""
from collections import deque
from pathlib import Path

from PIL import Image

SOURCE = Path(r"c:\Users\HalEl\Downloads\Animated Bullseye Target Breaking Apart.gif")
OUTPUT = Path(r"C:\repo\ShootingGallery\ShootingGallery\Content\Sprites\target_break_sheet.png")
COLUMNS, ROWS = 3, 3
# Near-neutral backdrop threshold (channel spread). Target-art pixels (gold,
# cream, red, brown, black rings) all exceed it. Dark ring outlines also
# exceed it and are enclosed by the target, not border-connected, so they
# survive regardless.
NEUTRAL_SPREAD = 12
# Any pixel this bright and near-neutral is backdrop even if a crack in the
# outline isolates it from the border flood.
BRIGHTNESS = 238


def load_frame(anim: Image.Image, index: int) -> Image.Image:
    """Return frame `index` composited over opaque white (RGBA)."""
    anim.seek(index)
    frame = anim.convert("RGBA")
    canvas = Image.new("RGBA", frame.size, (255, 255, 255, 255))
    canvas.alpha_composite(frame)
    return canvas


def key_background(frame: Image.Image) -> Image.Image:
    """Flood-fill from the borders; make near-neutral flood pixels transparent.

    The fill spreads only through near-neutral pixels (max channel spread
    <= NEUTRAL_SPREAD), which covers the radial-gradient backdrop from its
    bright centre to its dark corners, while the target's saturated/textured
    art blocks the fill. Afterwards, any remaining bright near-neutral pixel
    is also keyed so isolated backdrop pockets survive no cracks in the
    outline. Dark ring outlines are spread > NEUTRAL_SPREAD or enclosed by
    saturated art, so they stay.
    """
    w, h = frame.size
    px = frame.load()
    visited = bytearray(w * h)
    queue: deque[tuple[int, int]] = deque()
    for x in range(w):
        for y in (0, h - 1):
            queue.append((x, y))
    for y in range(h):
        for x in (0, w - 1):
            queue.append((x, y))
    while queue:
        x, y = queue.popleft()
        idx = y * w + x
        if visited[idx]:
            continue
        visited[idx] = 1
        r, g, b, _ = px[x, y]
        if max(r, g, b) - min(r, g, b) <= NEUTRAL_SPREAD:
            px[x, y] = (r, g, b, 0)
            if x > 0:
                queue.append((x - 1, y))
            if x + 1 < w:
                queue.append((x + 1, y))
            if y > 0:
                queue.append((x, y - 1))
            if y + 1 < h:
                queue.append((x, y + 1))
    for y in range(h):
        for x in range(w):
            r, g, b, a = px[x, y]
            if a and min(r, g, b) >= BRIGHTNESS and max(r, g, b) - min(r, g, b) <= NEUTRAL_SPREAD:
                px[x, y] = (r, g, b, 0)
    return frame


def main() -> None:
    anim = Image.open(SOURCE)
    if anim.n_frames != COLUMNS * ROWS:
        raise SystemExit(f"expected {COLUMNS * ROWS} frames, got {anim.n_frames}")
    fw, fh = anim.size
    sheet = Image.new("RGBA", (fw * COLUMNS, fh * ROWS), (0, 0, 0, 0))
    for i in range(COLUMNS * ROWS):
        cell = key_background(load_frame(anim, i))
        sheet.paste(cell, ((i % COLUMNS) * fw, (i // COLUMNS) * fh), cell)
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUTPUT)
    print(f"wrote {OUTPUT} ({sheet.size[0]}x{sheet.size[1]}, {COLUMNS}x{ROWS} frames of {fw}x{fh})")


if __name__ == "__main__":
    main()
