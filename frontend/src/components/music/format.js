/** 75 -> "1:15", 3725 -> "1:02:05". */
export function formatDuration(seconds) {
  if (!Number.isFinite(seconds) || seconds < 0) return '0:00'
  const s = Math.floor(seconds % 60)
  const m = Math.floor(seconds / 60) % 60
  const h = Math.floor(seconds / 3600)
  const pad = (n) => String(n).padStart(2, '0')
  return h ? `${h}:${pad(m)}:${pad(s)}` : `${m}:${pad(s)}`
}

/** Library tracks as player queue items. */
export function libraryItems(tracks) {
  return tracks.map((t) => ({
    kind: 'library',
    id: t.id,
    title: t.name,
    artist: t.artist,
    album: t.album,
    imageUrl: t.imageUrl,
    duration: t.durationSeconds,
  }))
}

/** Internet Archive tracks as player queue items. */
export function archiveItems(detail) {
  return detail.tracks.map((t) => ({
    kind: 'archive',
    id: `${detail.album.identifier}/${t.fileName}`,
    title: t.title,
    artist: t.artist || detail.album.artist,
    album: detail.album.title,
    imageUrl: detail.album.thumbUrl,
    duration: t.durationSeconds,
    streamUrl: t.streamUrl,
  }))
}
