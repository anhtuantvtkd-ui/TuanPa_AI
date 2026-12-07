"""TASK-0046: list the stroke colours of the horizontal wire rows in a plotted PDF.

Usage: python -I wire_pdf_colors_0046.py <pdf> [<pdf> ...]
Rows are the horizontal strokes, ordered top to bottom (WirePlot0046 draws row i at Y = -20*i;
the captured sample line at Y = +100 is the first row printed). Each output line: pdf, row, stroke RGB, segment count, max width.
Exit code 1 if the PDF has no strokes.
"""
import sys
import pymupdf


def rows(path):
    page = pymupdf.open(path)[0]
    found = {}
    for d in page.get_drawings():
        col = d.get("color")
        if col is None:
            continue
        for item in d["items"]:
            if item[0] != "l":
                continue
            p, q = item[1], item[2]
            if abs(p.y - q.y) > 0.5:
                continue
            key = round((p.y + q.y) / 2, 0)
            rgb = tuple(round(c * 255) for c in col)
            entry = found.setdefault(key, {})
            seg = entry.setdefault(rgb, [0, 0.0])
            seg[0] += 1
            seg[1] = max(seg[1], d.get("width") or 0.0)
    return [found[k] for k in sorted(found)]


def main(argv):
    bad = 0
    for path in argv:
        r = rows(path)
        if not r:
            print(path, "NO_STROKES")
            bad = 1
        for i, entry in enumerate(r):
            for rgb, (n, w) in entry.items():
                print("%s\trow%02d\t#%02X%02X%02X\tsegments=%d\twidth=%.3f" % (path.split("\\")[-1].split("/")[-1], i, rgb[0], rgb[1], rgb[2], n, w))
    return bad


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
