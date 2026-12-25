#!/bin/bash
# Takes the self-test out of the source, before anything of it goes to the public repo: bash tools/strip_selftest.sh, in a clean checkout.
# (The two files that see to it that it stays out may go on naming it.)
set -e
cd "$(dirname "$0")/.."
git rm -rq --ignore-unmatch tools/selftest
rm -rf tools/selftest
python - <<'P'
import re
s = open("WormholeDrive.csproj", encoding="utf-8", newline="").read()
s = re.sub(r"[ \t]*<!--(?:(?!-->).)*self-test(?:(?!-->).)*-->\s*?\n(?=\s*<ItemGroup Condition=\"'\$\(SelfTest\)')", "", s, flags=re.S | re.I)
s = re.sub(r"[ \t]*<ItemGroup Condition=\"'\$\(SelfTest\)' == 'true'\">.*?</ItemGroup>\r?\n", "", s, flags=re.S)
open("WormholeDrive.csproj", "w", encoding="utf-8", newline="").write(s)
P
git add WormholeDrive.csproj
git rm -q --cached --ignore-unmatch tools/strip_selftest.sh; rm -f tools/strip_selftest.sh
if grep -rIl --exclude-dir=.git --exclude-dir=bin --exclude-dir=obj --exclude-dir=release -E "SelfTest|selftest" . | grep -vE "^./tools/package.sh$|^./tests/RulesTests/GoneShipTests.cs$"; then echo "NOT CLEAN: the self-test is still named in the files above"; exit 1; fi
echo "The self-test is out of the source."
