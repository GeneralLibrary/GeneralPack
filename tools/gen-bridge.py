"""GeneralPack 专用：为 Semi.Avalonia 12.2.0 + Ursa.Themes.Semi 2.3.2 生成换肤桥接。

机制（2026-12-26 从源码核实）：
- 控件模板引用字符串键（ButtonSolidPrimaryBackground）；
- Themes/Light/*.axaml 里该字符串键是 <StaticResource ResourceKey="{x:Static semi:PaletteKeys.ColorPrimary}"/>
  （或字符串键链），在 Semi 字典作用域内固化成 Semi 蓝的快照；
- 因此外层必须逐键重定义字符串键才能换主色；palette 对象键本身也一并覆盖，
  供模板中 DynamicResource {x:Static PaletteKeys.ColorPrimary} 的直接引用生效。

输出：Bridges/Semi.axaml（palette 对象键覆盖 + 控件级字符串键重定义）。
"""
import collections
import os
import re
import sys

# palette 对象键成员名 -> GeneralPack token
PALETTE_FAMILY = {
    "ColorPrimary": "GeneralPackColorPrimary",
    "ColorPrimaryPointerover": "GeneralPackColorPrimaryHover",
    "ColorPrimaryActive": "GeneralPackColorPrimaryPressed",
    "ColorPrimaryDisabled": "GeneralPackColorPrimaryTintPressed",
    "ColorPrimaryLight": "GeneralPackColorPrimaryTint",
    "ColorPrimaryLightPointerover": "GeneralPackColorPrimaryTintHover",
    "ColorPrimaryLightActive": "GeneralPackColorPrimaryTintPressed",
}

TAG = re.compile(r"<StaticResource\b([^>]*)/>", re.S)
ATTR = re.compile(r'([\w:]+)="([^"]*)"')
XSTATIC = re.compile(r"^\{x:Static semi:PaletteKeys\.(\w+)\}$")


def collect(theme_dir):
    entries = collections.OrderedDict()
    for variant in ("Light", "Shared"):
        root = os.path.join(theme_dir, variant)
        if not os.path.isdir(root):
            continue
        for name in sorted(os.listdir(root)):
            if not name.endswith(".axaml") or name.startswith("_"):
                continue
            path = os.path.join(root, name)
            with open(path, encoding="utf-8") as f:
                text = f.read()
            for m in TAG.finditer(text):
                attrs = dict(ATTR.findall(m.group(1)))
                key, ref = attrs.get("x:Key"), attrs.get("ResourceKey")
                if key and ref:
                    entries.setdefault(key, (ref, f"{variant}/{name}"))
    return entries


def main():
    total = collections.OrderedDict()
    for theme_dir in sys.argv[1:]:
        total.update(collect(theme_dir))

    def resolves_to_primary(ref, depth=0):
        if depth > 8:
            return False
        m = XSTATIC.match(ref)
        if m:
            return m.group(1) in PALETTE_FAMILY
        if ref in total:
            return resolves_to_primary(total[ref][0], depth + 1)
        return False

    hits = collections.OrderedDict()
    for key, (ref, src) in total.items():
        if resolves_to_primary(ref):
            hits[key] = (ref, src)

    out = []
    out.append('<ResourceDictionary xmlns="https://github.com/avaloniaui"')
    out.append('                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"')
    out.append('                    xmlns:semi="https://irihi.tech/semi">')
    out.append("")
    out.append("    <!--")
    out.append("      换肤桥接（Semi 12.2.0 / Ursa.Themes.Semi 2.3.2，2026-12-26 源码统计生成）：")
    out.append("      1) palette 对象键覆盖——模板中 DynamicResource {x:Static semi:PaletteKeys.ColorPrimary}")
    out.append("         的直接引用跟随本库主色；")
    out.append("      2) 控件级字符串键重定义——Semi 字典内的别名条目会固化值快照，外层覆盖 palette 到不了它们，")
    out.append("         必须逐键重定义（沿别名链解析到 palette 主色族的字符串键，共 %d 条）。" % len(hits))
    out.append("      升级 Semi/Ursa 后用 tools/gen-bridge.py 重新生成。")
    out.append("    -->")
    out.append("")
    out.append("    <!-- ========== palette 主色族（对象键）========== -->")
    for member, token in PALETTE_FAMILY.items():
        out.append(f'    <SolidColorBrush x:Key="{{x:Static semi:PaletteKeys.{member}}}" Color="{{StaticResource {token}}}" />')
    out.append("")
    out.append("    <!-- ========== 控件级字符串键（沿别名链到主色族）========== -->")
    last_file = None
    for key, (ref, src) in hits.items():
        if src != last_file:
            out.append("")
            out.append(f"    <!-- {src} -->")
            last_file = src
        out.append(f'    <StaticResource x:Key="{key}" ResourceKey="{resolves_token(ref, total)}" />')
    out.append("</ResourceDictionary>")
    print("\n".join(out))


def resolves_token(ref, total, depth=0):
    m = XSTATIC.match(ref)
    if m:
        return PALETTE_FAMILY[m.group(1)]
    if ref in total and depth < 8:
        return resolves_token(total[ref][0], total, depth + 1)
    return ref


if __name__ == "__main__":
    main()
