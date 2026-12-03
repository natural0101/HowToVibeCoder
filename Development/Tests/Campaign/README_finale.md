# QA07 finale acceptance

`finale_qa07_20261204.json` records two completed native Windows QA07 checks,
at1920x1080 and1280x720, starting from the exact already-earned final checkpoint.
The parent campaign receipt and both finale receipts report native exit0,
no runtime log findings, and exact preference/save restoration.

Russian, English and Chinese Victory screens retain rankB, score95 and total
earned9590 (cash8205). Returning to the menu and choosing Continue restores
Victory with those values. New Game returns to floor1 with zero cash, income
and score. Ten native PNGs were independently rehashed and checked for the
requested dimensions; the compact evidence includes their filenames and hashes.

Root reported opening and accepting all10 fresh images. That visual acceptance
is recorded separately from the unchanged raw receipts, whose automated status
remains `PASS_REVIEW_REQUIRED`. Evidence preparation did not repeat visual review
or launch another Player.

These are synthetic UI interactions from an earned checkpoint, with no seeded
presentation/gameplay prerequisites. They do not prove native OS focus/input,
repeat the full campaign, or constitute shipping/installed-build acceptance.
Full campaign lineage is documented separately in this directory. No private
save contents, preference snapshots, backups or absolute local paths are embedded.
