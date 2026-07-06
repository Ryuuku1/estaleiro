import { useCallback, useState } from 'react'
import { pollJob, type JobAccepted, type JobDto } from '../../lib/estaleiro-api'

export interface JobRunnerState {
  /** Latest job snapshot while polling / after completion. */
  job: JobDto | null
  running: boolean
  /** Request/poll failure message or job.error when the job failed. */
  error: string | null
}

export interface JobRunner extends JobRunnerState {
  /** Starts a job (202 → jobId) and polls it to a terminal status. */
  run(start: () => Promise<JobAccepted>): Promise<JobDto | null>
  reset(): void
}

/**
 * Shared launch-and-poll state machine for the async endpoints (imports,
 * template extraction, exports): POST → 202 {jobId} → poll GET /jobs/{id}
 * every second until done/failed.
 */
export function useJobRunner(): JobRunner {
  const [state, setState] = useState<JobRunnerState>({ job: null, running: false, error: null })

  const run = useCallback(async (start: () => Promise<JobAccepted>): Promise<JobDto | null> => {
    setState({ job: null, running: true, error: null })
    try {
      const { jobId } = await start()
      const job = await pollJob(jobId, (snapshot) =>
        setState({ job: snapshot, running: true, error: null }),
      )
      setState({
        job,
        running: false,
        error: job.status === 'failed' ? (job.error ?? 'failed') : null,
      })
      return job
    } catch (cause) {
      const message = cause instanceof Error ? cause.message : String(cause)
      setState((previous) => ({ ...previous, running: false, error: message }))
      return null
    }
  }, [])

  const reset = useCallback(() => setState({ job: null, running: false, error: null }), [])

  return { ...state, run, reset }
}
