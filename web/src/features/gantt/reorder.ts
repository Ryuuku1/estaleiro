/**
 * Pure WBS reordering helpers. Operate on the document-ordered task list and return a new full
 * document order (task-id list) to persist via POST /reorder. Reordering happens WITHIN sibling
 * groups (same parent) and the flat order is rebuilt by pre-order traversal, so a moved task always
 * carries its whole subtree and the result stays a valid WBS (every parent before its descendants).
 */

export interface OrderNode {
  id: number
  parentId: number | null
}

const ROOT = -1

function childrenMap(tasks: readonly OrderNode[]): Map<number, number[]> {
  const ids = new Set(tasks.map((t) => t.id))
  const map = new Map<number, number[]>()
  for (const task of tasks) {
    const key = task.parentId != null && ids.has(task.parentId) ? task.parentId : ROOT
    const group = map.get(key)
    if (group) group.push(task.id)
    else map.set(key, [task.id])
  }
  return map
}

function flatten(map: ReadonlyMap<number, number[]>): number[] {
  const out: number[] = []
  const visit = (key: number) => {
    for (const id of map.get(key) ?? []) {
      out.push(id)
      visit(id)
    }
  }
  visit(ROOT)
  return out
}

function parentKeyOf(tasks: readonly OrderNode[], id: number): number {
  const ids = new Set(tasks.map((t) => t.id))
  const task = tasks.find((t) => t.id === id)
  return task && task.parentId != null && ids.has(task.parentId) ? task.parentId : ROOT
}

/**
 * Bubbles the selected tasks one step up/down within each sibling group (multi-select aware:
 * a contiguous selected block moves as a unit; a block already at the edge stays put).
 * Returns the new full order, or null when nothing can move.
 */
export function moveSelected(
  tasks: readonly OrderNode[],
  selected: ReadonlySet<number>,
  direction: 'up' | 'down',
): number[] | null {
  if (selected.size === 0) return null
  const map = childrenMap(tasks)
  let changed = false

  for (const [key, ids] of map) {
    const next = [...ids]
    if (direction === 'up') {
      for (let i = 1; i < next.length; i += 1) {
        if (selected.has(next[i]) && !selected.has(next[i - 1])) {
          ;[next[i - 1], next[i]] = [next[i], next[i - 1]]
          changed = true
        }
      }
    } else {
      for (let i = next.length - 2; i >= 0; i -= 1) {
        if (selected.has(next[i]) && !selected.has(next[i + 1])) {
          ;[next[i], next[i + 1]] = [next[i + 1], next[i]]
          changed = true
        }
      }
    }
    map.set(key, next)
  }

  return changed ? flatten(map) : null
}

/**
 * Moves `dragId` within its sibling group to just before/after `targetId`. Both must share a parent
 * (drag is constrained to reorder siblings). Returns the new full order, or null when the move is
 * invalid or a no-op.
 */
export function moveWithinSiblings(
  tasks: readonly OrderNode[],
  dragId: number,
  targetId: number,
  placeBefore: boolean,
): number[] | null {
  if (dragId === targetId) return null
  const dragParent = parentKeyOf(tasks, dragId)
  if (dragParent !== parentKeyOf(tasks, targetId)) return null

  const map = childrenMap(tasks)
  const group = map.get(dragParent)
  if (!group) return null

  const without = group.filter((id) => id !== dragId)
  const targetIndex = without.indexOf(targetId)
  if (targetIndex < 0) return null

  const insertAt = placeBefore ? targetIndex : targetIndex + 1
  const originalIndex = group.indexOf(dragId)
  // No-op when dropping back into the same slot.
  if (insertAt === originalIndex || insertAt === originalIndex + 1) {
    // still allow when crossing (handled by filter), but skip true no-ops:
    if (
      (placeBefore && group[originalIndex + 1] === targetId) ||
      (!placeBefore && group[originalIndex - 1] === targetId)
    ) {
      return null
    }
  }

  without.splice(insertAt, 0, dragId)
  map.set(dragParent, without)
  return flatten(map)
}

/** The sibling of `dragId` (child of the same parent) that lies on the path down to `hoverId`. */
export function siblingOnPath(
  tasks: readonly OrderNode[],
  dragId: number,
  hoverId: number,
): number | null {
  const parent = parentKeyOf(tasks, dragId)
  const byId = new Map(tasks.map((t) => [t.id, t] as const))
  let current: number | null = hoverId
  const guard = new Set<number>()
  while (current != null && !guard.has(current)) {
    guard.add(current)
    if (parentKeyOf(tasks, current) === parent) return current
    current = byId.get(current)?.parentId ?? null
  }
  return null
}
