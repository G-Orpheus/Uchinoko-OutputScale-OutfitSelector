"""Keep the Workbench preview and the atlas integrity render on the same sides."""


def cull_outline_backs(meta):
    """Avoid rendering an inverted outline shell over the front of the model."""
    slots = list(meta.get("slots", {}).values())
    # Workbench can only apply culling to the entire view. A two-sided skirt
    # or hair card must stay visible, including when side information is absent.
    if any(s.get("double_sided") is not False for s in slots):
        return False
    names = (str(slot.get("orig_name") or "").casefold() for slot in slots)
    return any("outline" in name or "輪郭" in name for name in names)
