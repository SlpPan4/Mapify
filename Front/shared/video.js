export const TIKTOK_ORIGIN = 'https://www.tiktok.com'

export function isTimedVideo(startSec, endSec) {
  return startSec != null || endSec != null
}

export function normalizeStart(startSec) {
  return Math.max(0, startSec ?? 0)
}

export function formatTimecode(seconds) {
  const wholeSeconds = Math.max(0, Math.floor(seconds ?? 0))
  return `${Math.floor(wholeSeconds / 60)}:${String(wholeSeconds % 60).padStart(2, '0')}`
}

export function fragmentLabel(startSec, endSec) {
  const start = formatTimecode(normalizeStart(startSec))
  return endSec == null
    ? `From ${start}`
    : `Fragment ${start}–${formatTimecode(endSec)}`
}

export function parseTimecode(value) {
  const text = String(value ?? '').trim()
  if (!text) return null

  const clock = text.match(/^(\d+):(\d{1,2}(?:\.\d+)?)$/)
  if (clock) {
    const minutes = Number(clock[1])
    const seconds = Number(clock[2])
    return seconds < 60 ? minutes * 60 + seconds : Number.NaN
  }

  if (!/^(?:\d+(?:\.\d+)?|\.\d+)$/.test(text)) return Number.NaN
  const seconds = Number(text)
  return Number.isFinite(seconds) ? seconds : Number.NaN
}

export function getVideoEmbed(url, startSec = null, endSec = null) {
  const trimmedUrl = url.trim()
  const timed = isTimedVideo(startSec, endSec)
  const start = normalizeStart(startSec)

  const youtube = trimmedUrl.match(
    /(?:youtube\.com\/(?:watch\?[^#]*v=|shorts\/|embed\/)|youtu\.be\/)([\w-]{6,})/,
  )
  if (youtube?.[1]) {
    const suffix = timed
      ? `?start=${Math.floor(start)}&rel=0${endSec == null ? '' : `&end=${Math.ceil(endSec)}`}`
      : ''
    return {
      kind: 'iframe',
      platform: 'youtube',
      id: youtube[1],
      src: `https://www.youtube.com/embed/${youtube[1]}${suffix}`,
    }
  }

  const tiktok = trimmedUrl.match(/tiktok\.com\/(?:@[\w.-]+\/)?video\/(\d+)/)
  if (tiktok?.[1]) {
    return {
      kind: 'iframe',
      platform: 'tiktok',
      id: tiktok[1],
      src: timed
        ? `https://www.tiktok.com/player/v1/${tiktok[1]}?loop=0&autoplay=0&rel=0&controls=1`
        : `https://www.tiktok.com/embed/v2/${tiktok[1]}`,
    }
  }

  const instagram = trimmedUrl.match(/instagram\.com\/(?:p|reel|reels)\/([\w-]+)/)
  if (instagram?.[1]) {
    return {
      kind: 'iframe',
      platform: 'instagram',
      id: instagram[1],
      src: `https://www.instagram.com/p/${instagram[1]}/embed`,
    }
  }

  if (/\.(mp4|webm|ogg|ogv|mov)([?#].*)?$/i.test(trimmedUrl)) {
    return { kind: 'video', platform: 'direct', id: null, src: trimmedUrl }
  }

  return { kind: 'link', platform: 'unknown', id: null, src: null }
}

function finiteNumber(value) {
  return typeof value === 'number' && Number.isFinite(value) ? value : null
}

function playerCommand(type, value) {
  return {
    type,
    ...(value === undefined ? {} : { value }),
    'x-tiktok-player': true,
  }
}

export function createTikTokFragmentHandler({
  startSec = null,
  endSec = null,
  send,
  now = () => Date.now(),
}) {
  const start = normalizeStart(startSec)
  let ready = false
  let hasStarted = false
  let fragmentMode = true
  let disposed = false
  let lastLoopSeekAt = Number.NEGATIVE_INFINITY

  function seek(value) {
    send(playerCommand('seekTo', value))
  }

  function loopSeek() {
    const timestamp = now()
    if (timestamp - lastLoopSeekAt < 400) return
    lastLoopSeekAt = timestamp
    seek(start)
  }

  function handleMessage(event) {
    if (
      disposed
      || event.origin !== TIKTOK_ORIGIN
      || event.data?.['x-tiktok-player'] !== true
    ) return

    const data = event.data
    if (data.type === 'onPlayerReady') {
      ready = true
      if (fragmentMode) seek(start)
      return
    }

    if (data.type === 'onStateChange') {
      if (data.value === 1) {
        if (ready && !hasStarted) {
          if (fragmentMode) seek(start)
          hasStarted = true
        }
      } else if (data.value === 0 && fragmentMode && hasStarted) {
        loopSeek()
        send(playerCommand('play'))
      }
      return
    }

    if (data.type !== 'onCurrentTime' || !fragmentMode) return
    const value = data.value
    const currentTime = finiteNumber(
      typeof value === 'object' && value !== null
        ? value.currentTime
        : value ?? data.currentTime,
    ) ?? finiteNumber(data.currentTime)
    const duration = finiteNumber(
      typeof value === 'object' && value !== null ? value.duration : null,
    ) ?? finiteNumber(data.duration)
    const effectiveEnd = endSec ?? duration
    if (currentTime !== null && effectiveEnd !== null && currentTime >= effectiveEnd - 0.2) {
      loopSeek()
    }
  }

  return {
    handleMessage,
    setFragmentMode(active) {
      if (disposed || fragmentMode === active) return
      fragmentMode = active
      if (active) {
        lastLoopSeekAt = Number.NEGATIVE_INFINITY
        seek(start)
      }
    },
    dispose() {
      disposed = true
    },
  }
}
