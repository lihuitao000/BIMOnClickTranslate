#!/usr/bin/env python3
"""校验双平台插件产物：文件完整性、清单一致性、类名存在、无宿主 SDK DLL 混入、部署包可用。"""
import json
import os
import re
import sys
import xml.etree.ElementTree as ET
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "artifacts")
errors = []
checks = []


def ok(msg):
    checks.append(msg)
    print("[OK]", msg)


def fail(msg):
    errors.append(msg)
    print("[FAIL]", msg)


def check_file(path, label, min_size=1):
    if not os.path.isfile(path) or os.path.getsize(path) < min_size:
        fail(f"{label} 缺失或为空")
        return False
    ok(f"{label} 存在（{os.path.getsize(path)} bytes）")
    return True


def dll_contains_class(path, full_class):
    if not os.path.isfile(path):
        return False
    data = open(path, "rb").read()
    simple = full_class.split(".")[-1]
    return (full_class.encode("utf-8") in data or full_class.encode("utf-16le") in data
            or simple.encode("ascii") in data)


def check_revit():
    base = os.path.join(ART, "revit")
    if not os.path.isdir(base):
        fail("缺少目录 revit")
        return
    for name in ("BimTranslate.Revit.dll", "BimTranslate.addin", "glossary.tsv", "USER_GUIDE.md"):
        check_file(os.path.join(base, name), f"revit/{name}")

    manifest = os.path.join(base, "BimTranslate.addin")
    try:
        root = ET.parse(manifest).getroot()
    except Exception as exc:
        fail(f"revit 清单 XML 解析失败：{exc}")
        return
    if root.tag != "RevitAddIns":
        fail(f"revit 清单根节点应为 RevitAddIns，实际 {root.tag}")
    else:
        ok("revit 清单根节点为 RevitAddIns")
    addin = root.find("AddIn")
    if addin is None:
        fail("revit 清单缺少 AddIn 节点")
        return
    expected_class = "BimTranslate.Revit.TranslateApplication"
    if addin.findtext("Assembly") != "BimTranslate.Revit.dll":
        fail("revit AddIn/Assembly 应为 BimTranslate.Revit.dll")
    else:
        ok("revit AddIn/Assembly = BimTranslate.Revit.dll")
    if addin.findtext("FullClassName") != expected_class:
        fail(f"revit FullClassName 应为 {expected_class}")
    else:
        ok(f"revit FullClassName = {expected_class}")
    addin_id = addin.findtext("AddInId") or ""
    if not re.match(r"^[0-9A-Fa-f]{8}-([0-9A-Fa-f]{4}-){3}[0-9A-Fa-f]{12}$", addin_id):
        fail(f"revit AddInId 不是合法 GUID：{addin_id}")
    else:
        ok("revit AddInId 格式合法")
    if addin.findtext("Type") is not None or addin.attrib.get("Type") == "Application":
        ok("revit AddIn Type=Application")
    else:
        fail("revit AddIn 缺少 Type=Application")
    if addin.findtext("Assembly") and dll_contains_class(os.path.join(base, addin.findtext("Assembly")), expected_class):
        ok(f"revit 程序集中包含入口类 {expected_class}")
    else:
        fail(f"revit 程序集中未找到入口类 {expected_class}")
    forbidden = [n for n in os.listdir(base) if n.lower().startswith(("revitapi", "glodon."))]
    if forbidden:
        fail(f"revit 不应包含宿主 SDK DLL：{forbidden}")
    else:
        ok("revit 未混入宿主 SDK DLL")


def check_shuwei():
    base = os.path.join(ART, "shuwei")
    nested = os.path.join(base, "BimTranslate.Shuwei")
    if not os.path.isdir(base):
        fail("缺少目录 shuwei")
        return
    check_file(os.path.join(base, "BimTranslate.addin"), "shuwei/BimTranslate.addin")
    check_file(os.path.join(base, "BimTranslate.Shuwei.json"), "shuwei/BimTranslate.Shuwei.json")
    for name in ("BimTranslate.Shuwei.dll", "glossary.tsv", "USER_GUIDE.md"):
        check_file(os.path.join(nested, name), f"shuwei/BimTranslate.Shuwei/{name}")

    manifest = os.path.join(base, "BimTranslate.addin")
    try:
        root = ET.parse(manifest).getroot()
    except Exception as exc:
        fail(f"shuwei 清单 XML 解析失败：{exc}")
        return
    if root.tag != "AddIns":
        fail(f"shuwei 清单根节点应为 AddIns，实际 {root.tag}")
    else:
        ok("shuwei 清单根节点为 AddIns")
    addin = root.find("AddIn")
    if addin is None:
        fail("shuwei 清单缺少 AddIn 节点")
        return
    expected_class = "BimTranslate.Shuwei.TranslateApplication"
    expected_asm = r"BimTranslate.Shuwei\BimTranslate.Shuwei.dll"
    if addin.findtext("Assembly") != expected_asm:
        fail(f"shuwei AddIn/Assembly 应为 {expected_asm}，实际 {addin.findtext('Assembly')}")
    else:
        ok("shuwei AddIn/Assembly = " + expected_asm)
    if addin.findtext("FullClassName") != expected_class:
        fail(f"shuwei FullClassName 应为 {expected_class}")
    else:
        ok(f"shuwei FullClassName = {expected_class}")
    addin_id = addin.findtext("AddInId") or ""
    if not re.match(r"^[0-9A-Fa-f]{8}-([0-9A-Fa-f]{4}-){3}[0-9A-Fa-f]{12}$", addin_id):
        fail(f"shuwei AddInId 不是合法 GUID：{addin_id}")
    else:
        ok("shuwei AddInId 格式合法")
    dll_path = os.path.join(base, expected_asm.replace("\\", os.sep))
    if dll_contains_class(dll_path, expected_class):
        ok(f"shuwei 程序集中包含入口类 {expected_class}")
    else:
        fail(f"shuwei 程序集中未找到入口类 {expected_class}")

    # JSON manifest 与 .addin 保持一致
    try:
        data = json.load(open(os.path.join(base, "BimTranslate.Shuwei.json"), encoding="utf-8-sig"))
        ok("shuwei JSON 清单解析成功")
        if data.get("manifestVersion") != "1.0":
            fail("shuwei JSON manifestVersion 应为 1.0")
        else:
            ok("shuwei JSON manifestVersion = 1.0")
        if (data.get("id") or "").lower() != addin_id.lower():
            fail("shuwei JSON id 与 .addin AddInId 不一致")
        else:
            ok("shuwei JSON id 与 .addin AddInId 一致")
        main_dll = (data.get("mainDll") or "").replace("\\", "/").lstrip("./")
        if os.path.isfile(os.path.join(base, main_dll.replace("/", os.sep))):
            ok("shuwei JSON mainDll 指向存在的程序集：" + main_dll)
        else:
            fail("shuwei JSON mainDll 指向的文件不存在：" + main_dll)
        entry = data.get("entryCommand") or ""
        if entry == "BimTranslate.Shuwei.TranslateCommand" and dll_contains_class(dll_path, entry):
            ok("shuwei JSON entryCommand 与程序集匹配")
        else:
            fail("shuwei JSON entryCommand 不匹配：" + entry)
    except Exception as exc:
        fail(f"shuwei JSON 清单解析失败：{exc}")

    forbidden = []
    for folder, _, files in os.walk(base):
        for n in files:
            if n.lower().startswith(("revitapi", "glodon.")):
                forbidden.append(os.path.join(os.path.relpath(folder, base), n))
    if forbidden:
        fail(f"shuwei 不应包含宿主 SDK DLL：{forbidden}")
    else:
        ok("shuwei 未混入宿主 SDK DLL")


def check_zips():
    release_zip = os.path.join(ART, "BIMOnClickTranslate-v1.0.1.zip")
    if not os.path.isfile(release_zip):
        fail("缺少发布压缩包 BIMOnClickTranslate-v1.0.1.zip")
    else:
        with zipfile.ZipFile(release_zip) as z:
            names = set(z.namelist())
        expected = {
            "revit/BimTranslate.addin", "revit/BimTranslate.Revit.dll",
            "revit/glossary.tsv", "revit/USER_GUIDE.md",
            "shuwei/BimTranslate.addin", "shuwei/BimTranslate.Shuwei.json",
            "shuwei/BimTranslate.Shuwei/BimTranslate.Shuwei.dll",
            "shuwei/BimTranslate.Shuwei/glossary.tsv",
            "shuwei/BimTranslate.Shuwei/USER_GUIDE.md",
        }
        missing = sorted(expected - names)
        if missing:
            fail(f"发布压缩包缺少文件：{missing}")
        else:
            ok(f"发布压缩包共 {len(names)} 个文件，双平台结构完整")

    deploy_zip = os.path.join(ART, "BIMOnClickTranslate-Shuwei-Deploy.zip")
    if not os.path.isfile(deploy_zip):
        fail("缺少数维一键部署包 BIMOnClickTranslate-Shuwei-Deploy.zip")
        return
    with zipfile.ZipFile(deploy_zip) as z:
        names = set(z.namelist())
        ps1 = z.read("deploy_shuwei.ps1")
        bat = z.read("deploy_shuwei.bat")
    expected = {
        "deploy_shuwei.bat", "deploy_shuwei.ps1", "uninstall_shuwei.bat",
        "payload/BimTranslate.addin", "payload/BimTranslate.Shuwei.json",
        "payload/BimTranslate.Shuwei/BimTranslate.Shuwei.dll",
        "payload/BimTranslate.Shuwei/glossary.tsv",
    }
    missing = sorted(expected - names)
    if missing:
        fail(f"数维部署包缺少文件：{missing}")
    if not any(n.startswith("README") for n in names):
        fail("数维部署包缺少 README 说明文件")
    if not missing and any(n.startswith("README") for n in names):
        ok(f"数维部署包共 {len(names)} 个文件，脚本与 payload 完整")
    if not ps1.startswith(b"\xef\xbb\xbf"):
        fail("deploy_shuwei.ps1 应带 UTF-8 BOM，避免 Windows PowerShell 5.1 中文乱码")
    else:
        ok("deploy_shuwei.ps1 带 UTF-8 BOM")
    if bat.startswith(b"\xef\xbb\xbf"):
        fail("deploy_shuwei.bat 不应带 BOM")
    else:
        ok("deploy_shuwei.bat 无 BOM，兼容 cmd.exe")
    text = ps1.decode("utf-8-sig")
    if r"E:\Program Files\Glodon\GARCH" in text:
        ok("部署脚本默认安装目录为 E:\\Program Files\\Glodon\\GARCH")
    else:
        fail("部署脚本默认安装目录不是 E:\\Program Files\\Glodon\\GARCH")
    if "GARCH\\\\release" in text or r"GARCH\release" in text:
        ok("部署脚本包含注册表内部版本识别逻辑")
    else:
        fail("部署脚本缺少注册表内部版本识别逻辑")
    if "ExternalAddins" in text and "BimTranslate.Shuwei" in text:
        ok("部署脚本目标为 ExternalAddins/<版本>/BimTranslate.Shuwei")
    else:
        fail("部署脚本目标路径逻辑缺失")


def check_single_file_packages():
    # 修复“调用的目标发生了异常”：插件改为单文件 DLL（UI/Core 已编入），不再依赖额外程序集
    revit_dll = os.path.join(ART, "revit", "BimTranslate.Revit.dll")
    shuwei_dll = os.path.join(ART, "shuwei", "BimTranslate.Shuwei", "BimTranslate.Shuwei.dll")
    for path, label in ((revit_dll, "revit"), (shuwei_dll, "shuwei")):
        if not os.path.isfile(path):
            fail(f"{label} 单文件 DLL 缺失")
            continue
        data = open(path, "rb").read()
        need = [b"TranslationDialog", b"TranslationService", b"GlossaryTranslationProvider", b"ColorPickerWindow"]
        missing = [n.decode() for n in need if n not in data]
        if missing:
            fail(f"{label} 单文件 DLL 未包含内嵌类型：{missing}")
        elif len(data) < 80000:
            fail(f"{label} 单文件 DLL 体积异常（{len(data)} bytes），可能未合并 Core/UI")
        else:
            ok(f"{label} 单文件 DLL 已内置 UI/Core（{len(data)} bytes）")
    leftover = []
    for base in (os.path.join(ART, "revit"), os.path.join(ART, "shuwei")):
        for folder, _, files in os.walk(base):
            for n in files:
                if n in ("BimTranslate.UI.dll", "BimTranslate.Core.dll"):
                    leftover.append(os.path.join(folder, n))
    if leftover:
        fail(f"仍存在独立依赖 DLL，应只交付单文件插件：{leftover}")
    else:
        ok("发布目录不存在独立 BimTranslate.UI/Core 依赖 DLL（单文件部署）")


check_revit()
check_shuwei()
check_single_file_packages()
check_zips()

print("\n结果：%d 项通过，%d 项失败" % (len(checks), len(errors)))
sys.exit(1 if errors else 0)
