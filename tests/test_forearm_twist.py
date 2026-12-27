"""Check cooked arm weights, including quantization and template limitations."""
from pathlib import Path
import sys

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "pipeline" / "py"))
import build_avatar_variant as builder
import vp_meshrestore as vm


def arm_case(side="l", scale=1.0):
    arm = "lowerarm_" + side
    hand = "hand_" + side
    twist = "lowerarm_twist_01_" + side
    bones = {arm: {"parent": "upperarm_" + side}, hand: {"parent": arm}, twist: {"parent": arm}}
    # Deliberately off the principal axes. Source positions are Blender metres.
    sign = 1 if side == "l" else -1

    def pos(u, radius=0.0):
        return [(0.23 + sign*0.12*u)*scale, (0.05 - 0.16*u)*scale, (1.4 + 0.2*radius)*scale]

    heads = {k: vm.blender_pos_to_ue_cm(*pos(u)) for k, u in ((arm, 0), (hand, 1), (twist, 0.4))}
    return arm, hand, twist, bones, heads, pos


def fitted(vertices, bones, heads, budget=4):
    used = {k for v in vertices for k, w in v["weights"] if w > 0}
    return builder.distribute_forearm_twist(vertices, bones, heads, used, budget)


def packed(vertex, names, budget=4):
    raw = vm.encode_skin_weight(vertex["weights"], {k: i for i, k in enumerate(names)}, budget)
    assert sum(raw[budget:]) == 255
    return {names[i]: w for i, w in zip(raw[:budget], raw[budget:]) if w}


@pytest.mark.parametrize("side", ["l", "r"])
@pytest.mark.parametrize("scale", [0.01, 0.3, 0.5, 0.8, 1.0, 1.25, 100.0])
def test_twist_conserves_cooked_hand_and_finger_weights(side, scale):
    arm, hand, twist, bones, heads, pos = arm_case(side, scale)
    thumb = "thumb_01_" + side
    names = [arm, hand, twist, thumb]
    weights = [(arm, 0.535), (hand, 0.412), (thumb, 0.053)]
    vertices = [dict(pos=pos(u), weights=weights) for u in (0, 0.15, 0.35, 0.6, 0.8, 1.0)]
    before = packed(vertices[-1], names)
    result = fitted(vertices, bones, heads)
    assert all(v["weights"] == weights and len(weights) == 3 for v in vertices)
    assert fitted(vertices, bones, heads) == result
    assert fitted(result, bones, heads) == result
    assert result[:2] == vertices[:2]
    roll = []
    for vertex in result[2:]:
        after = packed(vertex, names)
        assert after[hand] == before[hand] and after[thumb] == before[thumb]
        assert after[arm] + after[twist] == before[arm]
        roll.append(after[twist])
    assert all(a < b for a, b in zip(roll, roll[1:]))
    assert 0.8 < roll[-1] / before[arm] < 0.9


def test_skip_unfitted_or_unexpected_arm_hierarchy():
    arm, hand, twist, bones, heads, pos = arm_case()
    vertices = [dict(pos=pos(1), weights=[(arm, 0.5), (hand, 0.5)])]
    for key in (arm, hand, twist):
        assert fitted(vertices, {k: v for k, v in bones.items() if k != key}, heads) == vertices
        assert fitted(vertices, bones, {k: v for k, v in heads.items() if k != key}) == vertices
    assert fitted(vertices, bones, None) == vertices
    for key in (twist, hand):
        assert fitted(vertices, dict(bones, **{key: {"parent": "spine_01"}}), heads) == vertices
    for replacement in (heads[hand], heads[arm], vm.blender_pos_to_ue_cm(*pos(0.4, 0.1))):
        assert fitted(vertices, bones, dict(heads, **{twist: replacement})) == vertices
    assert fitted(vertices, bones, dict(heads, **{hand: heads[arm]})) == vertices


def test_respect_explicit_roll_full_influences_and_remote_geometry():
    arm, hand, twist, bones, heads, pos = arm_case()
    mixed = dict(pos=pos(0.95), weights=[(arm, 0.6), (hand, 0.4)])
    explicit = dict(pos=pos(0.96), weights=[(arm, 0.2), (twist, 0.8)])
    assert fitted([mixed, explicit], bones, heads) == [mixed, explicit]
    assert fitted([mixed], bones, heads, budget=2) == [mixed]
    assert fitted([mixed], bones, heads, budget=8) != [mixed]
    untouched = [
        dict(pos=pos(0.95), weights=[(arm, 0.4), (hand, 0.4), ("thumb_01_l", 0.1), ("pinky_01_l", 0.1)]),
        dict(mixed, pos=pos(0.95, 0.7)), dict(mixed, pos=pos(1.6)),
        dict(pos=pos(0.95), weights=[("upperarm_l", 1.0)]),
    ]
    assert fitted(untouched, bones, heads) == untouched
    full = [mixed] + [dict(pos=pos(0.5), weights=[(str(i), 1.0)]) for i in range(254)]
    assert fitted(full, bones, heads) == full
