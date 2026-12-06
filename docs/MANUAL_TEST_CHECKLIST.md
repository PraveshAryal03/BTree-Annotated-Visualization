# Manual test checklist

CI runs every test with Qt offscreen, so it never opens a real window. Some
problems only show up in the real app: text that disappears in dark mode
(#46), or Skip to end stopping at the wrong place (#50). Run this list on each
OS before a release, and record the result in the table at the end.

It takes about 30 minutes per OS. Open a separate issue for each problem you
find, label it `p1` if it blocks a demo, and link it in the Notes column.

`visualizer/tools/scripted_pass.py` does the mechanical part of sections 1 to 5
in a real window and saves screenshots (see the top of the file for how to
run it). Run it first, then do the whole list by hand: the script can't tell
whether something looks right.

## 0. Setup

- [ ] Start from a fresh clone, not your usual working copy.
- [ ] Follow the README's "Run it from source" steps exactly as written. Note
      any step that didn't work as written.
- [ ] The app opens with the title "B-tree Step-by-Step Visualizer", an empty
      tree, and nothing cut off.
- [ ] If you're testing a release build, unzip it on a computer without
      Python and open it. Note the security warning the OS shows and check that
      the steps in `docs/RELEASE_NOTES.md` get past it.

## 1. Each tree at orders 3, 4 and 7

Do this for **B-tree**, **B+ tree** and **B\* tree**, at orders **3**, **4** and
**7**: nine combinations. Use the same keys each time so the trees can be
compared.

- [ ] Insert `10 20 30 40 50 60 70 80 90 100`. Step through the last insert to
      the end. The arrow follows the node being worked on, and the narration
      matches what you see.
- [ ] Delete `50`, then `10`, stepping through each one. A borrow, merge or
      redistribution shows a violet dashed group outline.
- [ ] Search for `70` (found) and `55` (not found).
- [ ] B+ and B\*: leaf links are drawn, internal keys are shaded as signposts.
- [ ] B\*: occupancy bars appear, and the order hint shows the root limit at
      order 4 ("root up to 4").
- [ ] Narration never says "key(s)", never says "N keys instead of N", and no
      step repeats the one before word for word.

## 2. Range search (all three trees)

- [ ] `20 60` lists 20 to 60 in the "Found so far" strip, in order.
- [ ] A backwards range, `60 20`, is refused with "Put the smaller number
      first: 20 60." and the tree is unchanged.
- [ ] `10-40` and `10 to 40` are accepted. `abc` shows an error under the box.
- [ ] A range with nothing in it, such as `51 59`, ends with an empty result
      and says so.

## 3. Navigation

- [ ] **Next** and **Previous** (and the → / ← keys) move one step.
- [ ] **Restart** (Home) goes to the first step of the first operation, even
      when you are several operations in.
- [ ] **Skip to end** (End) goes to the last step of the last operation.
- [ ] **Auto-play** (Space) steps on its own, the speed slider changes the
      pace, and it stops by itself at the end.
- [ ] Clicking an operation in **History**, or a line in **Steps**, jumps
      there.
- [ ] With the cursor in the key box, the arrow keys and Space type into the
      box instead of stepping.

## 4. Changing the tree type or order with a tree in place

- [ ] Change the order. A dialog asks to confirm. Answer **No**: the tree, the
      history and the order box are unchanged.
- [ ] Change the order again and answer **Yes**: a new, empty tree at the new
      order.
- [ ] Repeat both with the tree type.
- [ ] **Clear** asks first; **No** keeps everything.

## 5. Zoom, pan and window size

- [ ] Insert 60 keys at order 3, as two batches of 30 (one Insert takes at
      most 30 keys). The tree is not shrunk below a readable size;
      the view scrolls and follows the step.
- [ ] **−**, **+**, **Fit**, the mouse wheel, Ctrl + / Ctrl − / Ctrl 0 and
      dragging all work.
- [ ] Make the window as small as it will go, then maximize it. No button,
      label or narration text is cut off or overlapping.

## 6. Light and dark mode

Switch the OS between light and dark mode and repeat a few items from sections
1 to 3 in each.

- [ ] Every label, button, list and the narration text is readable. The app
      keeps its own light colours in OS dark mode, so look for white-on-white
      or black-on-black text.
- [ ] The confirm dialog and drop-downs are readable.

## Results

| OS | Version | Light | Dark | Tester | Date | Notes |
|----|---------|-------|------|--------|------|-------|
| Windows | | | | | | |
| macOS | 26.3.1 (Apple silicon) | pass (scripted) | pass (scripted) | scripted_pass.py | 2026-12-06 | 134 checks passed in a real window, screenshots reviewed. Dark used Qt's dark colour scheme, not the OS switch. Hand pass still needed. |
| Linux | | | | | | |

Use "pass", "fail (#issue)" or "not run" in the Light and Dark columns.
