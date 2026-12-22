import { resolveAssetUrl } from '@shared/sketch.js'

export const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5000/'
const API_KEY = import.meta.env.VITE_API_KEY || 'mapify-dev-admin-key'

function baseHeaders() {
  return {
    Accept: 'application/json',
    'X-Api-Key': API_KEY,
  }
}

function ensureTrailingSlash(url) {
  return url.endsWith('/') ? url : url + '/'
}

function buildUrl(path) {
  const base = ensureTrailingSlash(API_BASE_URL)
  const cleanPath = path.startsWith('/') ? path.slice(1) : path
  return base + cleanPath
}

export function resolveApiAssetUrl(url) {
  // The panel is hosted separately, so relative content URLs need the API origin.
  return resolveAssetUrl(url, API_BASE_URL)
}

function errorFromResponse(response, data) {
  if (response.status === 401) {
    return new Error('Unauthorized: invalid or missing API key. Check the VITE_API_KEY value.')
  }
  if (!response.ok) {
    return new Error(data?.error || data?.message || `HTTP ${response.status}`)
  }
  return null
}

async function parseResponse(response) {
  const text = await response.text()
  let data = null
  try {
    data = text ? JSON.parse(text) : null
  } catch {
    data = null
  }
  const error = errorFromResponse(response, data)
  if (error) throw error
  return data?.data ?? data
}

export async function get(path) {
  const response = await fetch(buildUrl(path), {
    headers: baseHeaders(),
  })
  return parseResponse(response)
}

export async function post(path, body) {
  const response = await fetch(buildUrl(path), {
    method: 'POST',
    headers: {
      ...baseHeaders(),
      'Content-Type': 'application/json',
    },
    body: JSON.stringify(body),
  })
  return parseResponse(response)
}

export async function put(path, body) {
  const response = await fetch(buildUrl(path), {
    method: 'PUT',
    headers: {
      ...baseHeaders(),
      'Content-Type': 'application/json',
    },
    body: JSON.stringify(body),
  })
  return parseResponse(response)
}

export async function patch(path, body) {
  const response = await fetch(buildUrl(path), {
    method: 'PATCH',
    headers: {
      ...baseHeaders(),
      'Content-Type': 'application/json',
    },
    body: JSON.stringify(body),
  })
  return parseResponse(response)
}

export async function del(path) {
  const response = await fetch(buildUrl(path), {
    method: 'DELETE',
    headers: baseHeaders(),
  })
  return parseResponse(response)
}

export function upload(path, file, onProgress) {
  return new Promise((resolve, reject) => {
    const request = new XMLHttpRequest()
    request.open('POST', buildUrl(path))
    Object.entries(baseHeaders()).forEach(([name, value]) => request.setRequestHeader(name, value))
    request.upload.addEventListener('progress', (event) => {
      if (event.lengthComputable) onProgress?.(Math.round((event.loaded / event.total) * 100))
    })
    request.addEventListener('load', () => {
      let data = null
      try {
        data = request.responseText ? JSON.parse(request.responseText) : null
      } catch {
        data = null
      }
      const error = errorFromResponse({ status: request.status, ok: request.status >= 200 && request.status < 300 }, data)
      if (error) reject(error)
      else resolve(data?.data ?? data)
    })
    request.addEventListener('error', () => reject(new Error('Upload failed. Check your connection.')))
    request.addEventListener('abort', () => reject(new Error('Upload was cancelled.')))
    const form = new FormData()
    form.append('file', file)
    request.send(form)
  })
}
