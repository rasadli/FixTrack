import { useEffect, useRef, useState } from 'react'
import { ApiError } from '../api/client'
import type { FieldError } from '../api/types'
import { useAuth } from '../auth/AuthContext'

interface ActionProblem {
  message: string
  details: FieldError[]
  status?: number
}

export function useCaseMutation() {
  const { request } = useAuth()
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
        setProblem(error instanceof ApiError
          ? { message: error.message, details: error.details, status: error.status }
          : { message: 'The case action could not be completed.', details: [] })
      }
    } finally {
      active.current = null
      if (!controller.signal.aborted) setPending(false)
    }
  }

  return { pending, problem, setProblem, submit }
}
