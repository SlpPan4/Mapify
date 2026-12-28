import test from 'node:test'
import assert from 'node:assert/strict'
import {
  createTikTokFragmentHandler,
  fragmentLabel,
  getVideoEmbed,
  parseTimecode,
  TIKTOK_ORIGIN,
} from './video.js'

function event(type, value, origin = TIKTOK_ORIGIN, extra = {}) {
  return {
    origin,
    data: { type, value, 'x-tiktok-player': true, ...extra },
  }
}

function handler(options = {}) {
  const commands = []
  let timestamp = 1000
  const instance = createTikTokFragmentHandler({
    startSec: 12,
    endSec: 27,
    send: (command) => commands.push(command),
    now: () => timestamp,
    ...options,
  })
  return {
    commands,
    instance,
    advance(milliseconds) {
      timestamp += milliseconds
    },
  }
}

test('timecode parser accepts seconds and mm:ss and treats blanks as omitted', () => {
  assert.equal(parseTimecode(''), null)
  assert.equal(parseTimecode('   '), null)
  assert.equal(parseTimecode(null), null)
  assert.equal(parseTimecode('12.5'), 12.5)
  assert.equal(parseTimecode('.5'), 0.5)
  assert.equal(parseTimecode('1:05'), 65)
  assert.equal(parseTimecode('2:03.25'), 123.25)
})

test('timecode parser rejects malformed, negative, and non-finite values', () => {
  for (const value of ['abc', '-1', '1:60', '1:2:3', 'Infinity', 'NaN', '1e3']) {
    assert.ok(Number.isNaN(parseTimecode(value)), value)
  }
})

test('embed URLs preserve untimed behavior and add only timed parameters', () => {
  const youtube = 'https://www.youtube.com/watch?v=dQw4w9WgXx4'
  const tiktok = 'https://www.tiktok.com/@user/video/7291234567890123456'
  assert.equal(getVideoEmbed(youtube).src, 'https://www.youtube.com/embed/dQw4w9WgXx4')
  assert.equal(
    getVideoEmbed(youtube, 12.4, 27.1).src,
    'https://www.youtube.com/embed/dQw4w9WgXx4?start=12&rel=0&end=28',
  )
  assert.equal(getVideoEmbed(tiktok).src, 'https://www.tiktok.com/embed/v2/7291234567890123456')
  assert.equal(
    getVideoEmbed(tiktok, 12, 27).src,
    'https://www.tiktok.com/player/v1/7291234567890123456?loop=0&autoplay=0&rel=0&controls=1',
  )
  assert.equal(fragmentLabel(12, 27), 'Fragment 0:12–0:27')
  assert.equal(fragmentLabel(12, null), 'From 0:12')
})

test('TikTok ignores wrong origins and messages without the player flag', () => {
  const { commands, instance } = handler()
  instance.handleMessage(event('onPlayerReady', null, 'https://evil.example'))
  instance.handleMessage({ origin: TIKTOK_ORIGIN, data: { type: 'onPlayerReady' } })
  instance.handleMessage({ origin: TIKTOK_ORIGIN, data: { type: 'onPlayerReady', 'x-tiktok-player': false } })
  assert.deepEqual(commands, [])
})

test('TikTok seeks on ready and only the first playing transition', () => {
  const { commands, instance } = handler()
  instance.handleMessage(event('onPlayerReady'))
  instance.handleMessage(event('onStateChange', 1))
  instance.handleMessage(event('onStateChange', 3))
  instance.handleMessage(event('onStateChange', 1))
  assert.deepEqual(commands, [
    { type: 'seekTo', value: 12, 'x-tiktok-player': true },
    { type: 'seekTo', value: 12, 'x-tiktok-player': true },
  ])
})

test('TikTok loops near the configured end and rate-limits boundary seeks', () => {
  const { commands, instance, advance } = handler()
  instance.handleMessage(event('onCurrentTime', 26.9))
  instance.handleMessage(event('onCurrentTime', 27))
  advance(399)
  instance.handleMessage(event('onCurrentTime', { currentTime: 27.1 }))
  assert.equal(commands.length, 1)
  advance(1)
  instance.handleMessage(event('onCurrentTime', { currentTime: 27.1 }))
  assert.equal(commands.length, 2)
  assert.deepEqual(commands[0], { type: 'seekTo', value: 12, 'x-tiktok-player': true })
})

test('TikTok uses reported duration when endSec is omitted in all supported event shapes', () => {
  const objectValue = handler({ endSec: null })
  objectValue.instance.handleMessage(event('onCurrentTime', { currentTime: 39.9, duration: 40 }))
  assert.equal(objectValue.commands.length, 1)

  const numericValue = handler({ endSec: null })
  numericValue.instance.handleMessage(event('onCurrentTime', 39.9, TIKTOK_ORIGIN, { duration: 40 }))
  assert.equal(numericValue.commands.length, 1)

  const topLevel = handler({ endSec: null })
  topLevel.instance.handleMessage({
    origin: TIKTOK_ORIGIN,
    data: { type: 'onCurrentTime', currentTime: 39.9, duration: 40, 'x-tiktok-player': true },
  })
  assert.equal(topLevel.commands.length, 1)
})

test('TikTok full-video mode disables automatic seeks and fragment mode resumes immediately', () => {
  const { commands, instance } = handler()
  instance.setFragmentMode(false)
  instance.handleMessage(event('onPlayerReady'))
  instance.handleMessage(event('onStateChange', 1))
  instance.handleMessage(event('onCurrentTime', 27))
  assert.deepEqual(commands, [])
  instance.setFragmentMode(true)
  assert.deepEqual(commands, [{ type: 'seekTo', value: 12, 'x-tiktok-player': true }])
})

test('TikTok restarts an ended fragment after playback started', () => {
  const { commands, instance } = handler()
  instance.handleMessage(event('onPlayerReady'))
  instance.handleMessage(event('onStateChange', 1))
  commands.length = 0
  instance.handleMessage(event('onStateChange', 0))
  assert.deepEqual(commands, [
    { type: 'seekTo', value: 12, 'x-tiktok-player': true },
    { type: 'play', 'x-tiktok-player': true },
  ])
})

test('TikTok handler stops all work after disposal', () => {
  const { commands, instance } = handler()
  instance.dispose()
  instance.handleMessage(event('onPlayerReady'))
  instance.handleMessage(event('onCurrentTime', 27))
  instance.setFragmentMode(false)
  instance.setFragmentMode(true)
  assert.deepEqual(commands, [])
})
