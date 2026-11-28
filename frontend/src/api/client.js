import axios from 'axios'
import { useAuthPrompt } from '@/stores/authPrompt'

const client = axios.create({
  baseURL: '/api',
  headers: { 'Content-Type': 'application/json' },
  timeout: 30000,
  withCredentials: true,
})

// Endpoints whose failures must never trigger an auth prompt (they *are* the auth flow).
const NO_PROMPT = [/^\/?auth\//, /^\/?setup/]

function toError(error) {
  const data = error.response?.data
  const message =
    data?.message || (typeof data === 'string' && data ? data : null) || error.message || 'Request failed'
  const err = new Error(message)
  err.status = error.response?.status ?? null
  err.response = error.response ?? null
  return err
}

// Auth-aware retry: the server answers
//   401                         -> nobody is logged in: ask who you are (member + PIN), then retry
//   403 "PIN_REQUIRED"          -> on a family display, re-enter your PIN to confirm, retry with X-Confirm-Pin
//   403 "ADMIN_PASSWORD_REQUIRED" -> admin areas need the admin password, then retry
// The user can cancel any prompt, in which case the original error is surfaced as "cancelled".
client.interceptors.response.use(
  (response) => response,
  async (error) => {
    const config = error.config || {}
    const status = error.response?.status
    const message = error.response?.data?.message
    const skip = config._authRetried || NO_PROMPT.some((re) => re.test(config.url || ''))

    if (!skip && (status === 401 || status === 403)) {
      const prompt = useAuthPrompt()
      let mode = null
      if (status === 401) mode = 'login'
      else if (message === 'PIN_REQUIRED') mode = 'pin'
      else if (message === 'ADMIN_PASSWORD_REQUIRED') mode = 'password'

      if (mode) {
        const result = await prompt.request(mode)
        if (!result) {
          const err = new Error('cancelled')
          err.cancelled = true
          err.status = status
          return Promise.reject(err)
        }
        const retry = { ...config, _authRetried: true, headers: { ...config.headers } }
        // A PIN just typed to log in also confirms this action, so nobody is asked twice in a row.
        if (result.pin) retry.headers['X-Confirm-Pin'] = result.pin
        return client(retry)
      }
    }
    return Promise.reject(toError(error))
  },
)

/** Unwraps response data. */
export const get = (url, params) => client.get(url, { params }).then((r) => r.data)
export const post = (url, body, config) => client.post(url, body, config).then((r) => r.data)
export const put = (url, body) => client.put(url, body).then((r) => r.data)
export const patch = (url, body) => client.patch(url, body).then((r) => r.data)
export const del = (url) => client.delete(url).then((r) => r.data)

export default client
