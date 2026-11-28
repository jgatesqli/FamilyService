import { onMounted, onUnmounted } from 'vue'
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'

/**
 * Live updates. The server broadcasts "changed" with a list of topics (calendar, chores, meals, recipes,
 * shopping, photos, household, users, weather); views reload what they show when their topic changes.
 */
const listeners = new Map() // topic -> Set<callback>
let connection = null

function dispatch(topics) {
  for (const topic of topics || []) {
    for (const cb of listeners.get(topic) || []) {
      try {
        cb(topic)
      } catch (e) {
        console.error('Realtime listener failed', e)
      }
    }
  }
}

let pending = Promise.resolve()

/** (Re)connects; call after login/logout because the hub authenticates with the cookies at connect time. */
export function startRealtime() {
  // Serialize restarts so a stop() never interrupts a start() that is still negotiating.
  pending = pending.then(connect, connect)
  return pending
}

async function connect() {
  await stopRealtime()
  connection = new HubConnectionBuilder()
    .withUrl('/hubs/changes')
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.Warning)
    .build()
  connection.on('changed', dispatch)
  // After a reconnect we may have missed messages; tell everyone to refresh.
  connection.onreconnected(() => dispatch([...listeners.keys()]))
  try {
    await connection.start()
  } catch (e) {
    console.warn('Realtime connection failed; will retry', e)
    setTimeout(() => connection && connection.state === 'Disconnected' && startRealtime(), 15000)
  }
}

export async function stopRealtime() {
  if (!connection) return
  const c = connection
  connection = null
  try {
    await c.stop()
  } catch {
    /* ignore */
  }
}

/** Calls `callback` whenever any of the given topics change, for the lifetime of the component. */
export function useRealtime(topics, callback) {
  const list = Array.isArray(topics) ? topics : [topics]
  onMounted(() => {
    for (const t of list) {
      if (!listeners.has(t)) listeners.set(t, new Set())
      listeners.get(t).add(callback)
    }
  })
  onUnmounted(() => {
    for (const t of list) listeners.get(t)?.delete(callback)
  })
}
