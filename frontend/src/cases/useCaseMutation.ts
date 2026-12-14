import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/client'
import type { FieldError } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { useFeedback } from '../feedback/FeedbackContext'

interface ActionProblem {
  message: string
  details: FieldError[]
  status?: number
}

export function useCaseMutation({ toastRequestErrors = false } = {}) {
  const { request } = useAuth()
  const notify = useFeedback()
  const active = useRef<AbortController | null>(null)
  const [pending, setPending] = useState(false)
  const [problem, setProblem] = useState<ActionProblem>()

  useEffect(() => () => active.current?.abort(), [])

  async function submit<T>(path: `/${string}`, method: 'POST' | 'PUT' | 'DELETE', body?: object) {
    if (active.current) return

    const controller = new AbortController()
    active.current = controller
    setPending(true)
    setProblem(undefined)
    try {
      const result = await request<T>(path, { method, body, signal: controller.signal })
      if (!controller.signal.aborted) return result
    } catch (error) {
      if (!controller.signal.aborted) {
        const problem = error instanceof ApiError
          ? {
              message: error.details.length > 0 ? 'Check the highlighted fields.' : error.message,
              details: error.details,
              status: error.status,
            }
          : { message: 'The case action could not be completed.', details: [] }
        if (toastRequestErrors && problem.details.length === 0) {
          notify(problem.message, 'error')
        } else {
          setProblem(problem)
        }
      }
    } finally {
      active.current = null
      if (!controller.signal.aborted) setPending(false)
    }
  }

  return { pending, problem, setProblem, submit }
}
