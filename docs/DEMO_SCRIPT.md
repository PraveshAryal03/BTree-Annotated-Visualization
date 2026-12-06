# Demo Script

A step-by-step script for demonstrating the visualizer: the B-tree, the
B+ tree and the B* tree. Follow it exactly and the demo needs no improvising.
Every tree shape and step number below was checked against `main`.

**Total time: about 20 minutes.**

| Part | What it shows | Time |
|------|---------------|------|
| 0. Setup | Launch the app, explain the screen | 3 min |
| 1. B-tree, order 3 | Split, borrow, merge | 5 min |
| 2. B+ tree, order 3 | Copy up, search to a leaf, range search, borrow and stale signpost | 6 min |
| 3. B* tree, order 4 | Root split, redistribute, 2→3 split | 5 min |
| 4. Wrap-up | Summary table, questions | 1 min |

How to read this script:

- **Type** means type into the box and press the button named.
- **Say** is a line to say out loud at that moment.
- **Step N** is the counter in the narration panel. You can also click line N
  in **Steps in this operation** on the right.
- Tree shapes are written as `root{child child}`. For example,
  `[20]{[10] [30]}` is a root `[20]` with two leaves, `[10]` and `[30]`.

---

## 0. Setup (3 min)

**Do this before the audience arrives:**

1. Open a terminal and run:

   ```bash
   cd visualizer
   .venv\Scripts\activate            # Windows
   source .venv/bin/activate         # macOS / Linux
   python -m btree_stepper
   ```

   If `.venv` does not exist yet, follow the setup in
   [DEVELOPMENT.md](DEVELOPMENT.md) first. Run `pytest -q` once to check the
   install. It should report every test passing.
2. Maximise the window. Set the display to 100–125% scaling so the keys are
   readable from the back of the room.
3. Close any other apps that may show notifications.
4. Open the backup material (see [Backup plan](#backup-plan)) in another
   window, in case you need it.

**In front of the audience:**

1. Point out the parts of the screen:
   - Top row: **Tree**, **Order**, **Value**, **Insert / Delete / Search**,
     **Clear tree**, and **Range** with **Search range**.
   - Centre: the tree.
   - Right: **History** (every operation) and **Steps in this operation**.
   - Bottom: the narration (phase badge, title, explanation) and the
     **⏮ Restart / ◀ Previous / Next step ▶ / Skip to end ⏭ / ▶ Auto-play**
     buttons.
2. **Say:** "Every click of Next is one idea: one comparison, one move down,
   or one change to the tree. The title says what happened and the text
   below it says why."
3. **Say:** "We use *order m* throughout: a node has at most m children and
   m − 1 keys. So at order 3, a node holds two keys, and the third key causes
   a split."

Use the **→** and **←** keys instead of clicking Next and Previous. It is
faster and keeps your eyes on the audience.

---

## 1. B-tree, order 3: split, borrow, merge (5 min)

**Set:** Tree = **B-tree**, Order = **3**.

### 1a. A split

1. **Type** `10 20` and press **Insert**. Press **Skip to end ⏭**.
   The tree is `[10 | 20]`, which is full.
2. **Type** `30` and press **Insert**. Step through all 9 steps with **→**.
   - **Step 5**, *Put 30 into the leaf: [10 | 20 | 30]*. The node now has
     one key too many.
   - **Step 6**, *Too many keys*. The node has a red outline.
     **Say:** "Red always means a node is breaking a rule right now."
   - **Step 7**, *Split: 20 moves up and becomes the new root*.
     **Say:** "In a B-tree the middle key *moves* up. It is no longer in a
     leaf. Remember this, because the B+ tree does it differently."
   - The result is `[20]{[10] [30]}`.

### 1b. A borrow

1. **Type** `40 50 60` and press **Insert**. Press **Skip to end ⏭**.
   The tree is `[20 | 40]{[10] [30] [50 | 60]}`.
2. **Type** `30` and press **Delete**. Step through all 11 steps.
   - **Step 7**, *Too few keys: [ empty ]*. The leaf is outlined in red.
   - **Steps 8–9**: the left sibling `[10]` has only the minimum, but the
     right sibling `[50 | 60]` can lend a key.
   - **Step 10**, *Borrow through the parent: 50 goes up, 40 comes down*.
     **Say:** "The key can't jump straight across, because the parent key
     40 sits between the two siblings. It rotates through the parent."
   - The result is `[20 | 50]{[10] [40] [60]}`.

### 1c. A merge

1. **Type** `10` and press **Delete**. Step through all 10 steps.
   - **Step 7**: the right sibling `[40]` has only one key, so it can't lend.
   - **Step 8**, *Merge: [ empty ] + 20 + [40] → [20 | 40]*.
     **Say:** "No sibling can spare a key, so two nodes become one, and the
     parent key that separated them comes down into the middle. That is a
     2→1 merge. Keep it in mind for the B* tree."
   - The result is `[50]{[20 | 40] [60]}`.

---

## 2. B+ tree, order 3 (6 min)

**Set:** Tree = **B+ tree**. Confirm the "starts a new, empty tree" prompt.
Order stays **3**.

**Say:** "The B+ tree keeps every real key in a leaf. The keys in upper
nodes have a blue-grey fill: they are only signposts, copies that point the
way. The leaves are linked left to right by dashed arrows."

### 2a. Insert 10 20 30: copy up instead of move up

1. **Type** `10 20` and press **Insert**. Press **Skip to end ⏭**.
2. **Type** `30` and press **Insert**. Step through all 9 steps.
   - **Step 6**, *Too many keys: [10 | 20 | 30] has 3*.
   - **Step 7**, *Split the leaf: copy 20 up into a new root*.
     **Say:** "Same keys and the same split as the B-tree a minute ago,
     but now 20 is *copied* up and also stays in the leaf. That is why the
     right leaf is `[20 | 30]`, not `[30]`."
   - The result is root `[20]` with leaves `[10]` and `[20 | 30]`, joined by a
     leaf link.

### 2b. Search 20: always walk to a leaf

1. **Type** `20` and press **Search**. Step through all 5 steps.
   - **Step 2**, *Compare 20 with 20: equal, but 20 is only a signpost*.
     **Say:** "A B-tree would stop here. A B+ tree can't, because this 20 is
     only a copy, so it keeps going right."
   - **Step 5**, *Found 20 in the leaf!*
     **Say:** "Every B+ tree search goes all the way down, so every search
     takes the same number of steps."

### 2c. Range search 15 to 35

1. **Type** `15 35` in the **Range** box and press **Search range**.
   Step through all 10 steps.
   - **Steps 1–5**: one walk down to the leaf where 15 would be, `[10]`.
   - **Step 6**, *Follow the leaf link to [20 | 30]*. The followed link is drawn
     bold.
     **Say:** "We don't go back up the tree. The leaf link takes us straight
     to the next leaf. This is the main reason B+ trees exist: databases
     scan ranges all the time."
   - **Steps 7–8**: 20 and 30 are collected. "Found so far" under the narration
     shows them.
   - **Step 10**, *Found 2 keys from 15 to 35*: the result is `20, 30`.

### 2d. A borrow, and the stale signpost

1. **Type** `40` and press **Insert**. Press **Skip to end ⏭**.
   The tree is `[20 | 30]{[10] [20] [30 | 40]}`.
2. **Type** `20` and press **Delete**. Step through all 12 steps.
   - **Step 2**: 20 is a signpost, so we keep going down. **Step 5**: 20 is
     removed from the leaf, leaving it empty.
   - **Steps 6–8**: the leaf is too small. `[10]` can't lend; `[30 | 40]` can.
   - **Step 9**, *Borrow 30 straight across from the right leaf*. **The root
     is outlined in red.**
     **Say:** "In a B+ tree, leaves can pass a key directly, without going
     through the parent. But look: the signposts above now point the wrong
     way. The red outline says the parent is out of date."
   - **Step 10**, *Update the signpost: 30 → 40*.
   - **Step 11**, *Update the old signpost: 20 → 30*.
     **Say:** "20 is gone from the leaves, but a copy of it was still sitting in
     the root as a signpost. A B-tree never has this problem, because it
     never copies keys. This is the price a B+ tree pays for the copies."
   - The result is `[30 | 40]{[10] [30] [40]}`.

---

## 3. B* tree, order 4 (5 min)

**Set:** Tree = **B* tree**, Order = **4**. Confirm the prompt.

Point at the hint next to Order: *(max 3 keys per node, root up to 4)*.
**Say:** "A B* tree keeps every node except the root at least two-thirds
full instead of half full. The bar under each node shows how full it is,
and the tick marks two-thirds."

### 3a. Fill the root, then the root split

1. **Type** `10 20 30 40` and press **Insert**. Press **Skip to end ⏭**.
   The root is `[10 | 20 | 30 | 40]`: four keys, though order 4 normally
   allows three.
   **Say:** "The root may hold more keys than other nodes. We will see why in
   a moment."
2. **Type** `50` and press **Insert**. Step through all 9 steps.
   - **Step 8**, *Root splits 1→2: [10 | 20] [30 | 40 | 50] under a new root
     [30]*.
     **Say:** "The root has no sibling to share with, so it splits 1→2 like a
     B-tree. If it had split at four keys, one half would have just one key,
     below the B* minimum of two. Waiting until it has five keys means both
     halves start at least two-thirds full."

### 3b. Redistribute instead of splitting

1. **Type** `60` and press **Insert**. Step through all 12 steps.
   - **Step 9**, *Too many keys: [30 | 40 | 50 | 60] has 4*.
     **Say:** "A B-tree or B+ tree would split right now."
   - **Step 10**: the left sibling `[10 | 20]` has room.
   - **Step 11**, *Redistribute*. Both leaves have a dashed violet outline.
     **Say:** "This is the B* tree's defining move. No split, no new node,
     and the tree did not grow. The keys slid sideways and the signpost
     changed from 30 to 40."
   - The result is `[40]{[10 | 20 | 30] [40 | 50 | 60]}`. Both leaves are full.

### 3c. Both full: split 2→3

1. **Type** `70` and press **Insert**. Step through all 15 steps.
   - **Step 10**: the left sibling `[10 | 20 | 30]` is full, so redistribution
     is impossible.
   - **Step 11**, *Both full: split 2→3*.
     **Say:** "A B-tree splits one node into two half-full nodes. A B* tree
     takes *two* full nodes, seven keys in all, and spreads them over
     *three* nodes."
   - **Step 12**, *Split 2→3 result: [10 | 20 | 30] [40 | 50] [60 | 70]*.
     All three nodes are outlined.
   - **Step 13**, *Copy 40 and 60 up as signposts*.
   - The result is `[40 | 60]{[10 | 20 | 30] [40 | 50] [60 | 70]}`.
     **Say:** "Every node is still at least two-thirds full. That's what
     the bars show."

---

## 4. Wrap-up (1 min)

**Say:** "Same idea, three different answers to the same questions."

| | B-tree | B+ tree | B* tree |
|---|---|---|---|
| Where keys live | Any node | Leaves only | Leaves only |
| On a split, the key going up | Moves | Copied (leaf), moves (internal) | Copied (leaf), moves (internal) |
| When a node is too full | Split 1→2 | Split 1→2 | Redistribute, else split 2→3 |
| Minimum fullness | About half | About half | About two-thirds |
| Range search | Up and down the tree | Along the leaf links | Not in this app yet; the leaves are linked as in a B+ tree |

Then take questions. For the reasoning behind each choice, see
[visualizer/docs/DESIGN_NOTES.md](../visualizer/docs/DESIGN_NOTES.md).

---

## If something goes wrong during the demo

| Problem | Fix |
|---------|-----|
| You went past a key step | Press **←**, or click the step in **Steps in this operation**. |
| You typed the wrong key | Click an earlier operation in **History** to go back to that point. **Clear tree** starts over. |
| Switching tree or order asks to confirm | Click **Yes**. It always starts a new, empty tree. |
| A step number doesn't match | Look for the step *title* in **Steps in this operation** instead. If narration changed after this script was written, the titles are still close. |
| Window too small to read | Maximise it, or lower the display scaling. |

## Backup plan

Prepare this the day before, on the demo machine if possible:

1. **Recording.** Run the whole script once and record the screen (for
   example, Windows Game Bar `Win + Alt + R`, macOS `Shift + Cmd + 5`, or
   OBS). Keep the file on the laptop *and* on a USB drive.
2. **Screenshots.** Take one screenshot at each **Say** line above. Put them in
   a folder, numbered in order, so you can click through them if the app
   won't start.
3. **Second machine.** Install the app on a second team member's laptop and
   check it runs.
4. **Last resort.** If no machine can run the app, run `pytest -q` to show
   that the test suite passes, then talk through the trees in this script
   using the summary table above.
