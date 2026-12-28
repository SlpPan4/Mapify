export const TIKTOK_ORIGIN = 'https://www.tiktok.com'

export function isTimedVideo(startSec?: number | null, endSec?: number | null): boolean
export function normalizeStart(startSec?: number | null): number
export function formatTimecode(seconds?: number | null): string
export function fragmentLabel(startSec?: number | null, endSec?: number | null): string
export function parseTimecode(value: unknown): number | null

export interface VideoEmbed {
  kind: 'iframe' | 'video' | 'link'
  platform: 'youtube' | 'tiktok' | 'instagram' | 'direct' | 'unknown'
  id: string | null
  src: string | null
}

export function getVideoEmbed(
  url: string,
  startSec?: number | null,
  endSec?: number | null,
): VideoEmbed

export interface TikTokPlayerCommand {
  type: 'seekTo' | 'play' | 'pause'
  value?: number
  'x-tiktok-player': true
}

export interface TikTokFragmentHandler {
  handleMessage(event: MessageEvent): void
  setFragmentMode(active: boolean): void
  dispose(): void
}

export function createTikTokFragmentHandler(options: {
  startSec?: number | null
  endSec?: number | null
  send(command: TikTokPlayerCommand): void
  now?(): number
}): TikTokFragmentHandler
