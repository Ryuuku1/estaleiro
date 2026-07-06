#!/usr/bin/env node
/**
 * Builds the anonymized Gantt-spike fixture (web/public/fixtures/plan-90d.json)
 * from the real (gitignored) fixtures/schedule.json.
 *
 * Leaf task names are replaced with "Artigo <n.n.n> — tarefa <id>" so the output
 * contains no client-identifiable text and is safe to commit. Summary / chapter /
 * milestone names are generic specialty terms and are kept as-is.
 *
 * Usage: node scripts/build-fixture.mjs [path-to-schedule.json]
 */
import { mkdir, readFile, writeFile } from 'node:fs/promises'
import { existsSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url))
const sourcePath =
    process.argv[2] ?? path.resolve(here, '..', '..', 'fixtures', 'schedule.json')
const outDir = path.resolve(here, '..', 'public', 'fixtures')
const outPath = path.join(outDir, 'plan-90d.json')

/** Client-identifiable terms that must never appear in the committed output. */
const bannedTerms = ['esposende', 'flup']

if (!existsSync(sourcePath)) {
    console.error(`[build-fixture] source not found: ${sourcePath}`)
    console.error('[build-fixture] real fixtures are gitignored — run this locally.')
    process.exit(1)
}

const schedule = JSON.parse(await readFile(sourcePath, 'utf8'))

// Hierarchical WBS-style numbering (1, 1.1, 1.1.1, …) in document order.
const counters = new Map()
let anonymized = 0

const tasks = schedule.tasks.map((task) => {
    counters.set(task.level, (counters.get(task.level) ?? 0) + 1)
    for (const level of [...counters.keys()]) {
        if (level > task.level) counters.delete(level)
    }
    const code = Array.from({ length: task.level }, (_, i) => counters.get(i + 1) ?? 1).join(
        '.',
    )

    const isLeaf = !task.summary && !task.milestone
    if (isLeaf) anonymized += 1

    return {
        id: task.id,
        level: task.level,
        name: isLeaf ? `Artigo ${code} — tarefa ${task.id}` : task.name,
        summary: task.summary,
        milestone: task.milestone,
        start_day: task.start_day,
        dur: task.dur,
        preds: task.preds,
    }
})

const output = { day0: schedule.day0, tasks }
const json = JSON.stringify(output)

const lower = json.toLowerCase()
for (const term of bannedTerms) {
    if (lower.includes(term)) {
        console.error(`[build-fixture] banned term "${term}" found in output — aborting.`)
        process.exit(1)
    }
}

await mkdir(outDir, { recursive: true })
await writeFile(outPath, json + '\n', 'utf8')

console.log(
    `[build-fixture] wrote ${outPath}: ${tasks.length} tasks, ` +
        `${anonymized} leaf names anonymized, day0=${output.day0}`,
)
