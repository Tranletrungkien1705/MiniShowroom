// Lớp gọi API JSON tới backend ASP.NET (cùng origin). Gửi kèm cookie org_key (multi-tenant).
const base = '/api/v1'

async function req(path, opts = {}) {
  const res = await fetch(base + path, {
    headers: { 'Content-Type': 'application/json' },
    credentials: 'same-origin',
    ...opts,
    body: opts.body ? JSON.stringify(opts.body) : undefined
  })
  const text = await res.text()
  const data = text ? JSON.parse(text) : null
  if (!res.ok) throw new Error(data?.error || `Lỗi ${res.status}`)
  return { data, cache: res.headers.get('X-Cache') }
}

async function downloadBlob(path, fallbackFilename) {
  const res = await fetch(base + path, { credentials: 'same-origin' })
  if (!res.ok) {
    let message = `Lỗi ${res.status}`
    try {
      const text = await res.text()
      const data = text ? JSON.parse(text) : null
      if (data?.error) message = data.error
    } catch { /* ignore non-json error */ }
    throw new Error(message)
  }
  const blob = await res.blob()
  const cd = res.headers.get('Content-Disposition') || ''
  const utf8Match = cd.match(/filename\*=UTF-8''([^;]+)/i)
  const plainMatch = cd.match(/filename="?([^";]+)"?/i)
  const filename = utf8Match
    ? decodeURIComponent(utf8Match[1])
    : (plainMatch ? plainMatch[1] : fallbackFilename)

  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = filename
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

export const api = {
  dashboard: () => req('/dashboard'),
  models: (activeOnly = false) => req(`/models?activeOnly=${activeOnly}`),
  createModel: (b) => req('/models', { method: 'POST', body: b }),
  leads: (stage, q) => req(`/leads?${stage != null ? `stage=${stage}&` : ''}${q ? `q=${encodeURIComponent(q)}` : ''}`),
  lead: (id) => req(`/leads/${id}`),
  createLead: (b) => req('/leads', { method: 'POST', body: b }),
  advance: (id, to) => req(`/leads/${id}/advance`, { method: 'POST', body: { to } }),
  bookTestDrive: (b) => req('/testdrives', { method: 'POST', body: b }),
  setTdStatus: (id, status) => req(`/testdrives/${id}/status`, { method: 'POST', body: { status } }),
  deals: (status) => req(`/deals${status != null ? `?status=${status}` : ''}`),
  deal: (id) => req(`/deals/${id}`),
  createDeal: (b) => req('/deals', { method: 'POST', body: b }),
  dealAction: (id, to) => req(`/deals/${id}/action`, { method: 'POST', body: { to } }),
  assignVehicle: (id, b) => req(`/deals/${id}/assign-vehicle`, { method: 'POST', body: b }),
  exportExcel: () => downloadBlob('/export/showroom.xlsx', 'MiniShowroom-DuLieu.xlsx'),
  exportPdf: () => downloadBlob('/export/showroom.pdf', 'MiniShowroom-BaoCao.pdf'),
  exportModelQuotePdf: (id, code) => downloadBlob(`/export/models/${id}/quote.pdf`, `bao-gia-lan-banh-${code || id}.pdf`),
  exportDealProposalPdf: (id, code) => downloadBlob(`/export/deals/${id}/proposal.pdf`, `phieu-chot-deal-${code || id}.pdf`)
}

export const fmtMoney = (n) => (n ?? 0).toLocaleString('vi-VN') + ' ₫'
export const fmtDate = (s) => s ? new Date(s).toLocaleDateString('vi-VN') : '—'
export const fmtDateTime = (s) => s ? new Date(s).toLocaleString('vi-VN') : '—'

export const STAGES = ['Mới', 'Đã liên hệ', 'Đã lái thử', 'Đã báo giá', 'Đã đặt cọc', 'Đã giao xe', 'Mất khách']
export const SOURCES = ['Đến showroom', 'Hotline', 'Facebook', 'Website', 'Giới thiệu']
export const PAYMETHODS = ['Tiền mặt', 'Chuyển khoản', 'Trả góp']
