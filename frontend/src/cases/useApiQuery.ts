import { useEffect, useState } from 'react'
import { ApiError } from '../api/client'
import type { ApiResult } from '../api/types'
import { useAuth } from '../auth/AuthContext'

type QuerySnapshot<T> = {
  path: string | null
  attempt: number
  value: { result: ApiResult<T> } | { error: string }
}

export function useApiQuery<T>(path: `/${string}` | null) {
  const { request } = useAuth()
  const [attempt, setAttempt] = useState(0)
  const [snapshot, setSnapshot] = useState<QuerySnapshot<T>>()

  useEffect(() => {
    if (path === null) return

    const controller = new AbortController()
    request<T>(path, { signal: controller.signal })
      .then((result) => {
        if (!controller.signal.aborted) setSnapshot({ path, attempt, value: { result } })
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return
        const message = error instanceof ApiError ? error.message : 'Could not load this information.'
        setSnapshot({ path, attempt, value: { error: message } })
      })

    return () => controller.abort()
  }, [request, path, attempt])

  const current = snapshot?.path === path && snapshot.attempt === attempt ? snapshot.value : null
  return {
    result: current && 'result' in current ? current.result : undefined,
    error: current && 'error' in current ? current.error : undefined,
    loading: path !== null && current === null,
    retry: () => setAttempt((previous) => previous + 1),
    replace: (result: ApiResult<T>) => setSnapshot({ path, attempt, value: { result } }),
  }
}
