"""Timeline: every operation the learner ran, and which step is on screen.

Going back never changes the tree. A new operation always starts from the
tree produced by the *latest* operation and is added at the end, then the
view jumps to its first step. Nothing the learner did earlier is lost.
"""

from __future__ import annotations

from dataclasses import dataclass, replace

from .node import Node
from .steps import Operation, Rules, Step


@dataclass(frozen=True)
class Timeline:
    rules: Rules
    operations: tuple[Operation, ...] = ()
    op_index: int = -1
    step_index: int = 0

    @property
    def latest_tree(self) -> Node | None:
        return self.operations[-1].after if self.operations else None

    @property
    def current_operation(self) -> Operation | None:
        return self.operations[self.op_index] if self.op_index >= 0 else None

    @property
    def current_step(self) -> Step | None:
        op = self.current_operation
        return op.steps[self.step_index] if op else None

    @property
    def can_go_back(self) -> bool:
        return self.op_index > 0 or (self.op_index == 0 and self.step_index > 0)

    @property
    def can_go_forward(self) -> bool:
        op = self.current_operation
        if op is None:
            return False
        return (self.step_index < len(op.steps) - 1
                or self.op_index < len(self.operations) - 1)

    def add(self, operation: Operation) -> "Timeline":
        return replace(self, operations=self.operations + (operation,),
                       op_index=len(self.operations), step_index=0)

    def forward(self) -> "Timeline":
        if not self.can_go_forward:
            return self
        op = self.current_operation
        assert op is not None
        if self.step_index < len(op.steps) - 1:
            return replace(self, step_index=self.step_index + 1)
        return replace(self, op_index=self.op_index + 1, step_index=0)

    def back(self) -> "Timeline":
        if not self.can_go_back:
            return self
        if self.step_index > 0:
            return replace(self, step_index=self.step_index - 1)
        previous = self.operations[self.op_index - 1]
        return replace(self, op_index=self.op_index - 1,
                       step_index=len(previous.steps) - 1)

    def goto(self, op_index: int, step_index: int) -> "Timeline":
        if not 0 <= op_index < len(self.operations):
            raise IndexError("operation index out of range")
        if not 0 <= step_index < len(self.operations[op_index].steps):
            raise IndexError("step index out of range")
        return replace(self, op_index=op_index, step_index=step_index)

    def to_start(self) -> "Timeline":
        """Jump to the very first step of the very first operation."""
        return replace(self, op_index=0, step_index=0) if self.operations else self

    def to_end(self) -> "Timeline":
        """Jump to the very last step of the very last operation."""
        if not self.operations:
            return self
        last = len(self.operations) - 1
        return replace(self, op_index=last,
                       step_index=len(self.operations[last].steps) - 1)
