"""PNG export regression checks for embedded VRM images, without starting Blender."""
import importlib.util
from pathlib import Path
import sys
from types import SimpleNamespace

import numpy as np
import pytest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "pipeline" / "py"))
import vp_atlas
import vp_tex


@pytest.fixture
def importer(monkeypatch):
    removed = []
    monkeypatch.setitem(sys.modules, "bpy", SimpleNamespace(
        data=SimpleNamespace(images=SimpleNamespace(remove=removed.append))))
    monkeypatch.setitem(sys.modules, "vp_bl", SimpleNamespace(core=None))
    monkeypatch.setitem(sys.modules, "vp_modnorm", SimpleNamespace())
    monkeypatch.setattr(sys, "path", list(sys.path))
    spec = importlib.util.spec_from_file_location(
        "step01_import_vrm", ROOT / "pipeline" / "blender" / "step01_import_vrm.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module, removed


PIXELS = np.array([[[10, 20, 30, 255], [40, 50, 60, 127]]], dtype=np.uint8)


class LazyImage:
    """Blender 4.3 sets the original encoding when the copy first loads pixel data."""
    name = "embedded"
    filepath_raw = "original.jpg"
    packed_file = object()
    has_data = True

    def __init__(self, encoding, bad_save=False):
        self.original = self.file_format = encoding
        self.loaded = False
        self.bad_save = bad_save

    def copy(self):
        return LazyImage(self.original, self.bad_save)

    @property
    def size(self):
        if not self.loaded:
            self.file_format = self.original
            self.loaded = True
        return 2, 1

    def save(self):
        assert self.size == (2, 1)
        if self.file_format == "PNG" and not self.bad_save:
            vp_tex.encode_png(self.filepath_raw, PIXELS)
        else:
            Path(self.filepath_raw).write_bytes(b"\xff\xd8\xff\xe0JPEG")


@pytest.mark.parametrize("encoding", ["JPEG", "PNG"])
def test_packed_images_override_unrelated_external_names(importer, monkeypatch, tmp_path, encoding):
    module, removed = importer
    image = LazyImage(encoding)
    foreign = tmp_path / image.filepath_raw
    foreign.write_bytes(b"unrelated")
    monkeypatch.setattr(module, "get_base_color", lambda _: (image, [1] * 4, "OPAQUE", False))
    monkeypatch.setattr(module, "log_image_alpha", lambda *_: None)
    materials = [SimpleNamespace(name="A"), SimpleNamespace(name="B")]
    mesh = SimpleNamespace(data=SimpleNamespace(materials=materials))
    output = tmp_path / "textures"
    slots = module.extract_materials([mesh], str(output), [], [str(tmp_path)])
    assert [s["texture"] for s in slots.values()] == ["t00.png", "t00.png"]
    assert len(removed) == 1 and removed[0] is not image
    assert image.file_format == encoding and image.filepath_raw == "original.jpg"
    assert foreign.read_bytes() == b"unrelated"
    assert np.array_equal(vp_tex.decode_png(output / "t00.png")[2], PIXELS)


def test_bad_save_keeps_previous_png_and_releases_blender_copy(importer, tmp_path):
    module, removed = importer
    path = tmp_path / "t02.png"
    vp_tex.encode_png(path, PIXELS)
    before = path.read_bytes()
    with pytest.raises(RuntimeError, match="PNG"):
        module._save_embedded_png(LazyImage("JPEG", bad_save=True), str(path))
    assert len(removed) == 1
    assert path.read_bytes() == before and list(tmp_path.iterdir()) == [path]


def test_atlas_reuses_decoded_pixels_for_alpha_stats(monkeypatch, tmp_path):
    source = tmp_path / "t00.png"
    vp_tex.encode_png(source, PIXELS)
    calls, stats = [], []
    decode_png = vp_tex.decode_png

    def decode(path):
        calls.append(path)
        return decode_png(path)

    monkeypatch.setattr(vp_tex, "decode_png", decode)
    paths = [str(source), vp_atlas.solid_color_key((1, 1, 1, 1))]
    first = vp_atlas.build_atlas_from_paths(
        paths, cell_size=2, on_decode=lambda p, data: stats.append((p, vp_tex.alpha_stats(data))))
    assert calls == [str(source)] and stats == [(str(source), vp_tex.alpha_stats(PIXELS))]
    assert np.array_equal(first[0], vp_atlas.build_atlas_from_paths(paths, cell_size=2)[0])
