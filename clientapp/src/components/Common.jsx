import React, { useRef, useState } from 'react'

export function Badge({ text, css }) {
  return <span className={`badge ${css || 'secondary'}`}>{text}</span>
}

export function Flash({ msg }) {
  return msg ? <div className={`flash ${msg.ok ? 'ok' : 'err'}`}>{msg.text}</div> : null
}

export function Toast({ toast }) {
  if (!toast) return null
  return <div className={`toast ${toast.ok ? 'ok' : 'err'}`}>{toast.text}</div>
}

export function Modal({ title, onClose, wide = false, children }) {
  const backdropDown = useRef(false)
  return (
    <div
      className="modal-bg"
      role="dialog"
      aria-modal="true"
      onMouseDown={e => { backdropDown.current = e.target === e.currentTarget }}
      onClick={e => {
        if (backdropDown.current && e.target === e.currentTarget) onClose?.()
        backdropDown.current = false
      }}
    >
      <div className={`modal ${wide ? 'wide' : ''}`} onClick={e => e.stopPropagation()}>
        <div className="row" style={{ marginBottom: 12 }}>
          <h2 style={{ flex: 1, margin: 0 }}>{title}</h2>
          <button type="button" className="btn gray sm" style={{ flex: 'none' }} onClick={onClose}>Đóng</button>
        </div>
        {children}
      </div>
    </div>
  )
}

export function ConfirmModal({ title, message, confirmText = 'Xác nhận xóa', danger = true, onCancel, onConfirm }) {
  return (
    <Modal title={title} onClose={onCancel}>
      <p style={{ margin: '0 0 16px' }}>{message}</p>
      <div className="actions">
        <button className="btn gray sm" onClick={onCancel}>Hủy bỏ</button>
        <button className={`btn sm ${danger ? 'danger' : ''}`} onClick={onConfirm}>{confirmText}</button>
      </div>
    </Modal>
  )
}

export function Field({ label, children }) {
  return <div style={{ flex: 1, minWidth: 0 }}><label>{label}</label>{children}</div>
}

export function Pagination({ page, pageSize, total, totalPages, onPageChange, onPageSizeChange }) {
  const safeTotal = total ?? 0
  const safePages = Math.max(1, totalPages || 1)
  const safePage = Math.min(Math.max(1, page || 1), safePages)

  return (
    <div className="pager">
      <div className="pager-info">
        Trang {safePage} / {safePages} · Tổng {safeTotal} bản ghi
      </div>
      <div className="pager-controls">
        <span className="muted" style={{ fontSize: 12.5 }}>Hiển thị:</span>
        <select
          aria-label="Số dòng mỗi trang"
          value={pageSize}
          onChange={e => onPageSizeChange(Number(e.target.value))}
        >
          <option value={15}>15 / trang</option>
          <option value={25}>25 / trang</option>
          <option value={50}>50 / trang</option>
        </select>
        <button className="btn gray sm" disabled={safePage <= 1} onClick={() => onPageChange(1)}>«</button>
        <button className="btn gray sm" disabled={safePage <= 1} onClick={() => onPageChange(safePage - 1)}>Trước</button>
        <button className="btn gray sm" disabled={safePage >= safePages} onClick={() => onPageChange(safePage + 1)}>Sau</button>
        <button className="btn gray sm" disabled={safePage >= safePages} onClick={() => onPageChange(safePages)}>»</button>
      </div>
    </div>
  )
}

export const SHOWROOM_MEDIA_SPLIT_RE = /(?:\r?\n|;\s*(?=https?:|data:|\/)|,\s*(?=https?:|data:|\/))/i

export function splitShowroomMediaUrls(raw) {
  if (!raw) return []
  if (Array.isArray(raw)) return raw.map(x => String(x || '').trim()).filter(Boolean)
  const s = String(raw).trim()
  if (!s) return []
  return s.split(SHOWROOM_MEDIA_SPLIT_RE).map(x => x.trim()).filter(Boolean)
}

function escapeSvg(str = '') {
  return String(str)
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&apos;')
}

export function buildShowroomSvgDataUrl({ title = 'Showroom 3S', code = '', subtitle = '', kind = 'vehicle' } = {}) {
  const palette = kind === 'payment'
    ? ['#0369a1', '#e0f2fe', '#0c4a6e', 'CHỨNG TỪ / QR']
    : kind === 'accessory'
      ? ['#b45309', '#fef3c7', '#78350f', 'PHỤ KIỆN 3S']
      : ['#9d2a3f', '#fbeef0', '#5d1524', 'XE SHOWROOM 3S']
  const t = String(title || 'MiniShowroom').slice(0, 26)
  const c = String(code || '3S').slice(0, 18)
  const sub = String(subtitle || 'Hồ sơ trưng bày & bàn giao').slice(0, 32)
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="320" height="200" viewBox="0 0 320 200">
  <defs><linearGradient id="sg" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stop-color="${palette[1]}"/><stop offset="100%" stop-color="#ffffff"/></linearGradient></defs>
  <rect width="320" height="200" rx="14" fill="url(#sg)" stroke="${palette[0]}" stroke-opacity="0.28" stroke-width="2"/>
  <rect x="0" y="0" width="320" height="38" rx="14" fill="${palette[0]}"/>
  <rect x="0" y="24" width="320" height="14" fill="${palette[0]}"/>
  <text x="14" y="24" fill="#ffffff" font-family="Segoe UI, Arial, sans-serif" font-size="11.5" font-weight="700">${escapeSvg(palette[3])}</text>
  <text x="306" y="24" text-anchor="end" fill="#e2e8f0" font-family="Consolas, monospace" font-size="11" font-weight="700">${escapeSvg(c)}</text>
  <path d="M26 112l10-22h34l12 22z" fill="${palette[1]}" stroke="${palette[0]}" stroke-width="2.2"/>
  <circle cx="38" cy="114" r="6" fill="${palette[0]}"/>
  <circle cx="70" cy="114" r="6" fill="${palette[0]}"/>
  <text x="96" y="96" fill="#0f172a" font-family="Segoe UI, Arial, sans-serif" font-size="13.5" font-weight="700">${escapeSvg(t)}</text>
  <text x="96" y="118" fill="#475569" font-family="Segoe UI, Arial, sans-serif" font-size="11.5">${escapeSvg(sub)}</text>
  <rect x="14" y="154" width="292" height="28" rx="8" fill="${palette[1]}"/>
  <text x="160" y="172" text-anchor="middle" fill="${palette[2]}" font-family="Segoe UI, Arial, sans-serif" font-size="11" font-weight="700">MiniShowroom · Ảnh / Video / Brochure PDF</text>
</svg>`
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`
}

export function resolveShowroomThumb(candidate, fallbackMeta = {}) {
  const urls = splitShowroomMediaUrls(candidate)
  const valid = urls.find(u => /^data:image\//i.test(u) || /^blob:/i.test(u) || /^https?:\/\//i.test(u) || /^\/api\/v1\/(media|vina-media)\//i.test(u))
  return valid || buildShowroomSvgDataUrl(fallbackMeta)
}

export function loadShowroomMediaBundle(scopeKey) {
  if (!scopeKey) return { images: '', videos: '', pdfs: '' }
  return { images: '', videos: '', pdfs: '', ...mediaBundles.get(scopeKey) }
}

const mediaBundles = new Map()
const putBundle = async (scopeKey, bundle) => {
  const res = await fetch('/api/v1/media-bundles', { method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ scopeKey, bundle }) })
  if (!res.ok) throw new Error((await res.json().catch(() => ({}))).error || `Máy chủ trả lỗi ${res.status}`)
}

/** Nạp danh sách ảnh từ máy chủ; ảnh trước đây chỉ nằm trong trình duyệt này được đẩy lên một lần. */
export async function hydrateShowroomMedia() {
  const res = await fetch('/api/v1/media-bundles', { credentials: 'include' })
  if (!res.ok) throw new Error('Chưa tải được danh sách ảnh đính kèm.')
  mediaBundles.clear()
  for (const [k, v] of Object.entries(await res.json())) mediaBundles.set(k, v)
  for (const key of Object.keys(window.localStorage).filter(k => k.startsWith('msr_media_v1:'))) {
    const scope = key.slice('msr_media_v1:'.length)
    try {
      const old = JSON.parse(window.localStorage.getItem(key))
      if (!mediaBundles.has(scope)) { mediaBundles.set(scope, old); await putBundle(scope, old) }
      window.localStorage.removeItem(key)
    } catch (err) {
      console.warn('Giữ lại ảnh trong trình duyệt vì chưa đẩy lên được:', scope, err)
    }
  }
}

export async function saveShowroomMediaBundle(scopeKey, bundle) {
  if (!scopeKey) return
  mediaBundles.set(scopeKey, bundle || {})
  try {
    await putBundle(scopeKey, bundle || {})
  } catch (err) {
    window.alert(`Ảnh chưa lưu được: ${err.message}`)
  }
}

export async function uploadShowroomMediaFile(file, title = 'showroom') {
  if (!file) throw new Error('Chưa chọn tệp.')
  const fd = new FormData()
  fd.append('file', file)
  fd.append('title', title || file.name)
  const res = await fetch('/api/v1/vina-media/upload', { method: 'POST', credentials: 'include', body: fd })
  const json = await res.json().catch(() => ({}))
  if (!res.ok || !json?.url) throw new Error(json?.error || json?.message || `Tải tệp thất bại (${res.status}).`)
  return { url: json.url, mediaType: json.mediaType || (file.type.startsWith('video/') ? 'video' : file.type.includes('pdf') ? 'pdf' : 'image') }
}

export function InlineShowroomMediaBlock({
  title = 'Tư liệu Ảnh / Video / PDF',
  fallbackMeta = {},
  bundle,
  onChange,
  heading = 'Ảnh thực tế / Video giới thiệu / Tài liệu PDF',
}) {
  const [busy, setBusy] = useState(false)
  const [err, setErr] = useState('')
  const imgs = splitShowroomMediaUrls(bundle?.images)
  const vids = splitShowroomMediaUrls(bundle?.videos)
  const pdfs = splitShowroomMediaUrls(bundle?.pdfs)
  const thumb = resolveShowroomThumb(imgs[0] || '', fallbackMeta)

  const onFile = async (file) => {
    if (!file) return
    setBusy(true); setErr('')
    try {
      const up = await uploadShowroomMediaFile(file, title)
      const next = { ...(bundle || { images: '', videos: '', pdfs: '' }) }
      if (up.mediaType === 'video') next.videos = [...splitShowroomMediaUrls(next.videos), up.url].join('\n')
      else if (up.mediaType === 'pdf') next.pdfs = [...splitShowroomMediaUrls(next.pdfs), up.url].join('\n')
      else next.images = [...splitShowroomMediaUrls(next.images), up.url].join('\n')
      onChange?.(next)
    } catch (ex) {
      setErr(ex?.message || 'Tải tệp thất bại.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <div style={{ marginTop: 12, padding: 12, border: '1px solid var(--border)', borderRadius: 10, background: '#f8fafc' }}>
      <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8, flexWrap: 'wrap', gap: 8 }}>
        <strong style={{ fontSize: 13 }}>{heading}</strong>
        <label className="btn ghost xs" style={{ cursor: 'pointer', margin: 0 }}>
          {busy ? 'Đang tải...' : '+ Tải tệp Ảnh / Video / PDF'}
          <input
            type="file"
            accept="image/*,video/mp4,video/webm,application/pdf"
            style={{ display: 'none' }}
            disabled={busy}
            onChange={e => { const f = e.target.files?.[0]; e.target.value = ''; if (f) onFile(f) }}
          />
        </label>
      </div>
      {err && <div className="flash err" style={{ marginBottom: 8 }}>{err}</div>}
      <div className="grid-2" style={{ gap: 8, marginBottom: 10 }}>
        <Field label="URL Ảnh (mỗi dòng 1 URL)">
          <textarea rows={2} value={bundle?.images || ''} onChange={e => onChange?.({ ...bundle, images: e.target.value })} placeholder="https://... hoặc data:image/..." />
        </Field>
        <Field label="URL Video (MP4 / WebM)">
          <textarea rows={2} value={bundle?.videos || ''} onChange={e => onChange?.({ ...bundle, videos: e.target.value })} placeholder="https://...mp4 hoặc /api/v1/vina-media/file/..." />
        </Field>
        <Field label="URL Tài liệu / Brochure PDF">
          <textarea rows={2} value={bundle?.pdfs || ''} onChange={e => onChange?.({ ...bundle, pdfs: e.target.value })} placeholder="https://...pdf" />
        </Field>
      </div>
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10, alignItems: 'flex-start' }}>
        <img
          src={thumb}
          alt={title}
          style={{ width: 96, height: 64, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--border)', background: '#fff' }}
          onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = buildShowroomSvgDataUrl(fallbackMeta) }}
        />
        {imgs.slice(1, 5).map((u, i) => (
          <img key={i} src={resolveShowroomThumb(u, fallbackMeta)} alt={`${title} ${i + 2}`} style={{ width: 96, height: 64, objectFit: 'cover', borderRadius: 8, border: '1px solid var(--border)', background: '#fff' }} />
        ))}
        {vids.map((v, i) => (
          <video key={i} src={v} controls preload="metadata" style={{ width: 220, maxHeight: 130, borderRadius: 8, border: '1px solid var(--border)', background: '#0f172a' }} />
        ))}
        {pdfs.map((p, i) => (
          <a key={i} href={p} target="_blank" rel="noreferrer" className="btn ghost xs">📄 Mở PDF #{i + 1}</a>
        ))}
      </div>
    </div>
  )
}
