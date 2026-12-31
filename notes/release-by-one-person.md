# A release that one person can stand behind

A small project has no test team, no release manager and no certificate. People who download it still run it on the PC where they work.
This is the shortest list of steps that made a release here something to answer for.

| | |
| --- | --- |
| What it solves | "It works on my machine" as the only test before a download |
| Works with | Any project on GitHub with a program to download |
| Code | [release.yml](../.github/workflows/release.yml), [Build-Release.ps1](../tools/Build-Release.ps1), [ci.yml](../.github/workflows/ci.yml) |
| Tested | Releases 0.1.0, 1.0.0 and 1.1.0 of this project |
| Updated | 31 December 2026 |

## The list

**Before**

- [ ] All tests pass in the build that people get. Debug and release differ: "Run without installing" crashed only in the release build.
- [ ] They pass on a computer that is not yours. GitHub's servers had no Claude Desktop, only two processors and a clock that ticks every
      16 ms. Each of these three showed something.
- [ ] Somebody who did not build it has tried to break it. Seven independent reviews found more than 50 faults here that passing tests
      had missed. An AI assistant that gets only the code and the question can do this too. Let it prove each fault with an example.
- [ ] The documents say what is **not** tested. People forgive "not tested on Windows 10". They do not forgive finding out.

**The file**

- [ ] It is built from the tag, by GitHub, not on your PC.
- [ ] The version is the same in the program, the script, the change list and the tag, or the build stops.
- [ ] Its checksum is beside it, and the page says how to compare.
- [ ] The page says what Windows will show: "Windows protected your PC", because the file is not signed.

**After**

- [ ] Download it as everybody does, compare the checksum and install it over the version before. Settings must stay.
- [ ] Use it for a day. The log of the installed version showed the first complete sign-in and three updates survived. No test can do that.

## One command

```powershell
git tag -a v1.1.0 -m "v1.1.0"
git push origin v1.1.0
```

The workflow tests again, builds, takes the text for the release page from `CHANGELOG.md` and publishes. If a step fails, there is no
release. Nothing is uploaded by hand, so nothing can be the wrong file.

## Write down what you may claim

[FACTS.md](../docs/dev/FACTS.md) is one page with everything this project says about itself, tested or not. The README, the website and
the release notes may only say what is in it. That sounds like paperwork. It is what makes ten pages agree with each other, and an AI
assistant that writes for you needs it even more: it fills gaps with something that sounds right.

## What is missing here

- A signature. Without it the first people to download get a warning.
- A proof of where the file was built, such as GitHub's
  [artifact attestations](https://docs.github.com/en/actions/how-tos/secure-your-work/use-artifact-attestations/use-artifact-attestations).
- People with other PCs. Windows 10 and Arm are not tested. [You can help](../CONTRIBUTING.md).

## Take along

You cannot show that a program has no faults. You can show what you did to find them, and what you did not do.
