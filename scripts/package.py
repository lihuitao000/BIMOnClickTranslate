#!/usr/bin/env python3
"""生成发布压缩包与数维一键部署包。"""
import os
import shutil
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "artifacts")


def add_tree(zf, src_dir, arc_prefix=""):
    for base, dirs, files in os.walk(src_dir):
        dirs.sort()
        for name in sorted(files):
            path = os.path.join(base, name)
            rel = os.path.relpath(path, src_dir)
            arc = os.path.normpath(os.path.join(arc_prefix, rel)).replace(os.sep, "/")
            zf.write(path, arc)


# 1) 主发布包：revit/ 与 shuwei/ 两套标准部署结构
release_zip = os.path.join(ART, "BIMOnClickTranslate-v1.0.1.zip")
with zipfile.ZipFile(release_zip, "w", zipfile.ZIP_DEFLATED) as z:
    add_tree(z, os.path.join(ART, "revit"), "revit")
    add_tree(z, os.path.join(ART, "shuwei"), "shuwei")
print("RELEASE ZIP:", release_zip, os.path.getsize(release_zip), "bytes")

# 2) 数维一键部署包：脚本 + README + payload/
stage = os.path.join(ART, "deploy_shuwei")
payload = os.path.join(stage, "payload")
deploy_src = os.path.join(ROOT, "packaging", "Shuwei", "deploy")
shuwei_src = os.path.join(ART, "shuwei")

if os.path.isdir(stage):
    shutil.rmtree(stage)
os.makedirs(os.path.join(payload, "BimTranslate.Shuwei"))

for name in sorted(os.listdir(deploy_src)):
    shutil.copy2(os.path.join(deploy_src, name), os.path.join(stage, name))

shutil.copy2(os.path.join(shuwei_src, "BimTranslate.addin"), os.path.join(payload, "BimTranslate.addin"))
shutil.copy2(os.path.join(shuwei_src, "BimTranslate.Shuwei.json"), os.path.join(payload, "BimTranslate.Shuwei.json"))
shutil.copytree(os.path.join(shuwei_src, "BimTranslate.Shuwei"), os.path.join(payload, "BimTranslate.Shuwei"), dirs_exist_ok=True)

deploy_zip = os.path.join(ART, "BIMOnClickTranslate-Shuwei-Deploy.zip")
with zipfile.ZipFile(deploy_zip, "w", zipfile.ZIP_DEFLATED) as z:
    add_tree(z, stage)
print("DEPLOY ZIP:", deploy_zip, os.path.getsize(deploy_zip), "bytes")
