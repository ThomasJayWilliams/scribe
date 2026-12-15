#!/usr/bin/env python3
"""Minimal ExifTool stand-in for unit tests (no real binary)."""
from __future__ import annotations

import json
import sys


def main() -> int:
    args = sys.argv[1:]
    joined = " ".join(args)

    # Stdin tag reads: -json -Prompt|-Workflow -
    if "-" in args and "-json" in args:
        raw = sys.stdin.buffer.read()
        payload: dict[str, object] = {"SourceFile": "-"}
        if "-Prompt" in args or any(a.endswith("Prompt") for a in args):
            payload["Prompt"] = (
                '{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"},'
                '"_meta":{"title":"Load"}}}'
            )
        if "-Workflow" in args or any(a.endswith("Workflow") for a in args):
            payload["Workflow"] = '{"nodes":[],"links":[]}'
        # Probe with both tags
        print(json.dumps([payload]))
        return 0

    # Path metadata: -json ... file -execute ... marker
    if "-json" in args and "-execute" in args:
        tags = {
            "SourceFile": "asset.bin",
            "FileType": "PNG",
            "MIMEType": "image/png",
            "ImageWidth": 64,
            "ImageHeight": 48,
            "Megapixels": 0.003,
            "Prompt": (
                '{"1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":"a.safetensors"}}}'
            ),
        }
        print(json.dumps([tags]))
        print("ScribeHasWorkflow=1")
        return 0

    # Write / strip paths used by WriteComfyTagsAsync / StripAllAsync — echo stdin back.
    if "-o" in args or "-all=" in joined or "-overwrite_original" in args or "-TagsFromFile" in args:
        data = sys.stdin.buffer.read()
        # If -o outfile, write there; else stdout.
        if "-o" in args:
            out_idx = args.index("-o")
            out_path = args[out_idx + 1]
            with open(out_path, "wb") as fh:
                fh.write(data if data else b"stripped")
            return 0
        sys.stdout.buffer.write(data if data else b"ok")
        return 0

    # Default JSON empty object array
    print("[]")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
