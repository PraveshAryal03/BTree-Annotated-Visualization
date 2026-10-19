# B-Tree and B+Tree-Visualization
Welcome to the B-Tree and B+Tree Visualization project! This repository hosts a collaborative effort to implement visually engaging and interactive visualizations of B-Tree and B+Tree structures. The goal is to provide a comprehensive learning resource for understanding these fundamental data structures. This project is implemented as the CS4488 Capstone Project at Idaho State University.

# Project Overview

# What are B-Trees and B+Trees?
B-Trees and B+Trees are self-balancing tree data structures widely used in databases and file systems for efficient storage and retrieval of data. This project aims to create intuitive visualizations that showcase the dynamic behavior of these trees during various operations such as insertion, deletion, and search.

# Features
- Visualize B-Tree and B+Tree operations
- Step-by-step narration of insert, search and delete on both B-Tree and B+Tree, explaining each search step, split, merge and underflow as it happens
- Range search and range delete on the B-Tree, also narrated (B+Tree mode has no range operations, so the range button is disabled there)
- Allow user selection of the degree of the tree, for both B-Tree and B+Tree
- Differentiate between non-leaf and leaf nodes
- Animated representation of changes during tree operations

# Step-by-Step B-Tree Visualizer (new)
A second, learner-focused GUI in `src/StepVisualizerGUI` for **B-Trees and B+Trees**
(choose with the Tree type selector). Press **Next step ▶** to see every comparison, move
down a pointer, split, borrow, merge and leaf-link hop, each with a plain-English
explanation. Insert, delete, search, range search and range delete are all narrated. It uses **order m** (max children per node), so order 3 splits on the 3rd key.

```
dotnet run --project src/StepVisualizerGUI
```

See [docs/STEP_VISUALIZER.md](docs/STEP_VISUALIZER.md) for how it works and which issues
from the original GUI it fixes.

# Project Structure
- /src: Contains the source code for the B-Tree and B+Tree visualizations.
- /docs: Documentation files, including user guides and developer documentation.
- /tests: Unit tests for ensuring the reliability of the implementations.

# Documentation
Here is where the project management and other documentation documents can be linked.

# Diagrams
- Gantt Chart
- Task Breakdown Diagram
- Kanban Board
- Use Case Diagram
- Class Diagram
- Sequence Diagram
- Component Diagram
- Entity-Relationship Diagram
- Communication Diagram
- Deployment Diagram
- Class Diagram (detailed)
- Activity Diagram

# License
This project is licensed under the MIT License. 

# Past Contributors

- Andreas Kramer
- Tristan Anderson
- Dakota DeAnda
- Emily Elzinga
- Alice Giola
- Zackary Beck
