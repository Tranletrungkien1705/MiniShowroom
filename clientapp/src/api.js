// Lớp gọi API JSON tới backend ASP.NET (cùng origin). Hỗ trợ multi-tenant qua cookie org_key và header X-Api-Key.
const base = '/api/v1'
let activeApiKey = (typeof localStorage !== 'undefined' && localStorage.getItem('minishowroom_api_key')) || ''

export function setClientApiKey(key) {
  activeApiKey = key || ''
  if (typeof localStorage !== 'undefined') {
    if (activeApiKey) localStorage.setItem('minishowroom_api_key', activeApiKey)
    else localStorage.removeItem('minishowroom_api_key')
  }
}

function authHeaders() {
  return activeApiKey ? { 'X-Api-Key': activeApiKey } : {}
}

async function req(path, opts = {}) {
  const isRootApi = path.startsWith('/api/')
  const url = isRootApi ? path : base + path
  const res = await fetch(url, {
    headers: { 'Content-Type': 'application/json', ...authHeaders(), ...(opts.headers || {}) },
    credentials: 'same-origin',
    ...opts,
    body: opts.body ? JSON.stringify(opts.body) : undefined
  })
  const text = await res.text()
  let data = null
  try { data = text ? JSON.parse(text) : null } catch { data = { error: text } }
  if (!res.ok) throw new Error(data?.error || `Lỗi ${res.status}`)
  return { data, cache: res.headers.get('X-Cache') }
}

async function downloadBlob(path, fallbackFilename) {
  const res = await fetch(base + path, { credentials: 'same-origin', headers: authHeaders() })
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

function buildQuery(params) {
  const sp = new URLSearchParams()
  Object.entries(params || {}).forEach(([k, v]) => {
    if (v !== null && v !== undefined && v !== '') sp.set(k, String(v))
  })
  const s = sp.toString()
  return s ? `?${s}` : ''
}

export const api = {
  // Orgs / Tenant Switcher
  orgs: () => req('/orgs'),
  registerOrg: (name) => req('/api/orgs/register', { method: 'POST', body: { name } }),
  switchOrg: async (apiKey) => {
    const r = await req('/orgs/switch', { method: 'POST', body: { apiKey } })
    setClientApiKey(r.data.apiKey)
    return r
  },
  resetOrg: async () => {
    const r = await req('/orgs/reset', { method: 'POST' })
    setClientApiKey('')
    return r
  },

  // Dashboard & BI
  dashboard: () => req('/dashboard'),
  conversionFunnelReport: (params) => req(`/reports/conversion-funnel${buildQuery(params)}`),

  // Models CRUD
  models: (activeOnly = false, params = {}) => req(`/models${buildQuery({ activeOnly, ...params })}`),
  createModel: (b) => req('/models', { method: 'POST', body: b }),
  updateModel: (id, b) => req(`/models/${id}`, { method: 'PUT', body: b }),
  toggleModel: (id) => req(`/models/${id}/toggle`, { method: 'PATCH' }),
  deleteModel: (id) => req(`/models/${id}`, { method: 'DELETE' }),

  // Leads CRUD & Funnel
  leads: (stage, q, page, pageSize = 15, funnelStage = '') =>
    req(`/leads${buildQuery({ stage, funnelStage, q, page, pageSize: page ? pageSize : undefined })}`),
  lead: (id) => req(`/leads/${id}`),
  createLead: (b) => req('/leads', { method: 'POST', body: b }),
  updateLead: (id, b) => req(`/leads/${id}`, { method: 'PUT', body: b }),
  deleteLead: (id) => req(`/leads/${id}`, { method: 'DELETE' }),
  advance: (id, to) => req(`/leads/${id}/advance`, { method: 'POST', body: { to } }),
  transitionFunnel: (id, to, reason = '', dealId = null) =>
    req(`/leads/${id}/funnel`, { method: 'POST', body: { to, reason, dealId } }),

  // Test Drives CRUD
  testDrives: (params = {}) => req(`/testdrives${buildQuery(params)}`),
  bookTestDrive: (b) => req('/testdrives', { method: 'POST', body: b }),
  updateTestDrive: (id, b) => req(`/testdrives/${id}`, { method: 'PUT', body: b }),
  deleteTestDrive: (id) => req(`/testdrives/${id}`, { method: 'DELETE' }),
  setTdStatus: (id, status) => req(`/testdrives/${id}/status`, { method: 'POST', body: { status } }),

  // Deals CRUD & Handover
  deals: (status, q = '', page, pageSize = 15) =>
    req(`/deals${buildQuery({ status, q, page, pageSize: page ? pageSize : undefined })}`),
  deal: (id) => req(`/deals/${id}`),
  createDeal: (b) => req('/deals', { method: 'POST', body: b }),
  updateDeal: (id, b) => req(`/deals/${id}`, { method: 'PUT', body: b }),
  deleteDeal: (id) => req(`/deals/${id}`, { method: 'DELETE' }),
  dealAction: (id, to, cancelReason = '', enforceChecklistGuard = false) =>
    req(`/deals/${id}/action`, { method: 'POST', body: { to, cancelReason, enforceChecklistGuard } }),
  assignVehicle: (id, b) => req(`/deals/${id}/assign-vehicle`, { method: 'POST', body: b }),

  handovers: () => req('/handovers'),
  getHandover: (dealId) => req(`/deals/${dealId}/handover`),
  saveHandover: (dealId, b) => req(`/deals/${dealId}/handover`, { method: 'PUT', body: b }),
  completeHandover: (dealId) => req(`/deals/${dealId}/handover/complete`, { method: 'POST' }),

  // Calculator
  calculatorPresets: () => req('/calculator/presets'),
  simulateLoan: (b) => req('/calculator/simulate', { method: 'POST', body: b }),

  // Exports
  exportExcel: () => downloadBlob('/export/showroom.xlsx', 'MiniShowroom-DuLieu.xlsx'),
  exportPdf: () => downloadBlob('/export/showroom.pdf', 'MiniShowroom-BaoCao.pdf'),
  exportModelQuotePdf: (id, code) => downloadBlob(`/export/models/${id}/quote.pdf`, `bao-gia-lan-banh-${code || id}.pdf`),
  exportDealProposalPdf: (id, code) => downloadBlob(`/export/deals/${id}/proposal.pdf`, `phieu-chot-deal-${code || id}.pdf`),
  exportConversionFunnelExcel: (params) => downloadBlob(`/export/conversion-funnel.xlsx${buildQuery(params)}`, 'MiniShowroom-BaoCaoBI.xlsx'),
  exportConversionFunnelPdf: (params) => downloadBlob(`/export/conversion-funnel.pdf${buildQuery(params)}`, 'MiniShowroom-BaoCaoBI.pdf'),
  exportCalculatorExcel: (params) => downloadBlob(`/export/calculator-quote.xlsx${buildQuery(params)}`, 'DuToan-TraGop.xlsx'),
  exportCalculatorPdf: (params) => downloadBlob(`/export/calculator-quote.pdf${buildQuery(params)}`, 'DuToan-TraGop.pdf')
}

export const fmtMoney = (n) => (n ?? 0).toLocaleString('vi-VN') + ' ₫'
export const fmtDate = (s) => s ? new Date(s).toLocaleDateString('vi-VN') : '—'
export const fmtDateTime = (s) => s ? new Date(s).toLocaleString('vi-VN') : '—'

export const STAGES = ['Mới', 'Đã liên hệ', 'Đã lái thử', 'Đã báo giá', 'Đã đặt cọc', 'Đã giao xe', 'Mất khách']
export const FUNNEL_STAGES = [
  { id: 0, code: 'WalkIn', name: '1. Tiếp nhận (Walk-in)', css: 'secondary' },
  { id: 1, code: 'TestDriveScheduled', name: '2. Đã hẹn lái thử', css: 'info' },
  { id: 2, code: 'TestDriveDone', name: '3. Đã lái thử', css: 'primary' },
  { id: 3, code: 'Quoted', name: '4. Đã báo giá', css: 'primary' },
  { id: 4, code: 'DepositPaid', name: '5. Đã đặt cọc', css: 'warning' },
  { id: 5, code: 'BankLoanApproval', name: '6. Duyệt vay NH', css: 'info' },
  { id: 6, code: 'HandoverCompleted', name: '7. Hoàn tất giao xe', css: 'success' },
  { id: 7, code: 'Lost', name: 'Mất khách', css: 'danger' },
  { id: 8, code: 'Cancelled', name: 'Hủy hợp đồng', css: 'dark' }
]
export const SOURCES = ['Đến showroom', 'Hotline', 'Facebook', 'Website', 'Giới thiệu']
export const PAYMETHODS = ['Tiền mặt', 'Chuyển khoản', 'Trả góp']
export const TD_STATUSES = ['Đã hẹn', 'Hoàn thành', 'Không đến', 'Đã hủy']
export const DEAL_STATUSES = ['Báo giá', 'Đã cọc', 'Đã giao', 'Đã hủy']
