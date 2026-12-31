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

export function getClientApiKey() { return activeApiKey }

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

async function downloadPostBlob(path, payload, fallbackFilename) {
  const res = await fetch(base + path, {
    method: 'POST',
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', ...authHeaders() },
    body: JSON.stringify(payload)
  })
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
  registerOrg: (nameOrBody) => req('/api/orgs/register', { method: 'POST', body: typeof nameOrBody === 'string' ? { name: nameOrBody } : nameOrBody }),
  updateOrg: (id, body) => req(`/orgs/${id}`, { method: 'PUT', body }),
  // target: { orgId } hoặc { apiKey } (showroom vừa tạo). Server giữ lựa chọn trong cookie.
  switchOrg: async (target) => {
    const r = await req('/orgs/switch', { method: 'POST', body: target })
    setClientApiKey('')
    return r
  },
  resetOrg: async () => {
    const r = await req('/orgs/reset', { method: 'POST' })
    setClientApiKey('')
    return r
  },

  // Dashboard & BI
  dashboard: () => req('/dashboard'),
  workflowCounts: () => req('/workflow/counts'),
  conversionFunnelReport: (params) => req(`/reports/conversion-funnel${buildQuery(params)}`),
  enterpriseBi: (params) => req(`/reports/enterprise-bi${buildQuery(params)}`),

  // VIN Hold 48h & Plate Registration
  reserveVin48h: (id, b) => req(`/vehicles/${id}/reserve-48h`, { method: 'POST', body: b }),
  releaseVinHold: (id, approver = 'Giám đốc SR') => req(`/vehicles/${id}/release-hold`, { method: 'POST', body: { approver } }),
  registerDealPlate: (dealId, b) => req(`/deals/${dealId}/register-plate`, { method: 'POST', body: b }),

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
  testDriveRead: (params, signal) => req(`/testdrives${buildQuery(params)}`, { cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal }),
  testDriveModelsRead: signal => req(`/models${buildQuery({ activeOnly: true })}`, { cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal }),
  testDriveLeadsRead: signal => req('/leads', { cache: 'no-store', redirect: 'error', _vcRefreshRetried: true, signal }),
  bookTestDrive: (b) => req('/testdrives', { method: 'POST', body: b }),
  updateTestDrive: (id, b) => req(`/testdrives/${id}`, { method: 'PUT', body: b }),
  deleteTestDrive: (id) => req(`/testdrives/${id}`, { method: 'DELETE' }),
  setTdStatus: (id, status) => req(`/testdrives/${id}/status`, { method: 'POST', body: { status } }),

  // Deals, VIN Stock, Swap VIN & Handover
  deals: (status, q = '', page, pageSize = 15) =>
    req(`/deals${buildQuery({ status, q, page, pageSize: page ? pageSize : undefined })}`),
  deal: (id) => req(`/deals/${id}`),
  createDeal: (b) => req('/deals', { method: 'POST', body: b }),
  updateDeal: (id, b) => req(`/deals/${id}`, { method: 'PUT', body: b }),
  deleteDeal: (id) => req(`/deals/${id}`, { method: 'DELETE' }),
  dealAction: (id, to, cancelReason = '', enforceChecklistGuard = false) =>
    req(`/deals/${id}/action`, { method: 'POST', body: { to, cancelReason, enforceChecklistGuard } }),
  assignVehicle: (id, b) => req(`/deals/${id}/assign-vehicle`, { method: 'POST', body: b }),
  availableVehicles: (modelId) => req(`/vehicles/available${buildQuery({ modelId })}`),
  swapDealVin: (id, newVin, reason, actor = 'showroom-mgr') =>
    req(`/deals/${id}/swap-vin`, { method: 'POST', body: { newVin, reason, actor } }),

  handovers: () => req('/handovers'),
  getHandover: (dealId) => req(`/deals/${dealId}/handover`),
  saveHandover: (dealId, b) => req(`/deals/${dealId}/handover`, { method: 'PUT', body: b }),
  completeHandover: (dealId) => req(`/deals/${dealId}/handover/complete`, { method: 'POST' }),

  // Quotations & Multi-tier Approval
  quotations: (params = {}) => req(`/quotations${buildQuery(params)}`),
  quotation: (id) => req(`/quotations/${id}`),
  createQuotation: (b) => req('/quotations', { method: 'POST', body: b }),
  requestQuotationApproval: (id) => req(`/quotations/${id}/request-approval`, { method: 'POST' }),
  approveQuotation: (id, approver) => req(`/quotations/${id}/approve`, { method: 'POST', body: { approver } }),
  rejectQuotation: (id, reason) => req(`/quotations/${id}/reject`, { method: 'POST', body: { reason } }),
  sendQuotation: (id) => req(`/quotations/${id}/send`, { method: 'POST' }),
  convertQuotationToDeal: (id) => req(`/quotations/${id}/convert-to-deal`, { method: 'POST' }),

  // Payments & Bank Loans
  payments: (params = {}) => req(`/payments${buildQuery(params)}`),
  dealPayments: (dealId) => req(`/deals/${dealId}/payments`),
  createPayment: (dealId, b) => req(`/deals/${dealId}/payments`, { method: 'POST', body: b }),
  verifyPayment: (id, approver = 'Kế toán trưởng') => req(`/payments/${id}/verify`, { method: 'POST', body: { approver } }),

  loans: (params = {}) => req(`/loans${buildQuery(params)}`),
  createLoan: (b) => req('/loans', { method: 'POST', body: b }),
  transitionLoan: (id, b) => req(`/loans/${id}/transition`, { method: 'POST', body: b }),

  // 11 Wave 2-3 Master Resources
  mastersList: (resource, params = {}) => req(`/masters/${resource}${buildQuery(params)}`),
  mastersCreate: (resource, b) => req(`/masters/${resource}`, { method: 'POST', body: b }),
  mastersUpdate: (resource, id, b) => req(`/masters/${resource}/${id}`, { method: 'PUT', body: b }),
  mastersDelete: (resource, id) => req(`/masters/${resource}/${id}`, { method: 'DELETE' }),
  exportMasterExcel: (resource, q = '') => downloadBlob(`/masters/${resource}/export.xlsx${buildQuery({ q })}`, `MiniShowroom-Master-${resource}.xlsx`),
  exportMasterPdf: (resource, q = '') => downloadBlob(`/masters/${resource}/export.pdf${buildQuery({ q })}`, `MiniShowroom-Master-${resource}.pdf`),

  // Outbox & Audit
  outbox: (params = {}) => req(`/system/outbox${buildQuery(params)}`),
  retryOutbox: (id) => req(`/system/outbox/${id}/retry`, { method: 'POST' }),
  auditLogs: (params = {}) => req(`/system/audit${buildQuery(params)}`),

  // VIN Unit P&L Waterfall & 3-Party Bank Escrow (F&I)
  vinPnlSummary: () => req('/vin-pnl/summary'),
  vinPnlUnits: (params = {}) => req(`/vin-pnl/units${buildQuery(params)}`),
  simulateVinMargin: (b) => req('/vin-pnl/simulate-margin', { method: 'POST', body: b }),
  vinPnlEscrow: (params = {}) => req(`/vin-pnl/escrow${buildQuery(params)}`),
  vinPnlEscrowAudit: (id) => req(`/vin-pnl/escrow/${id}/audit`),
  advanceEscrowDisbursement: (id, b = {}) => req(`/vin-pnl/escrow/${id}/advance-disbursement`, { method: 'POST', body: b }),
  batchDisburseEscrow: (b) => req('/vin-pnl/escrow/batch-disburse', { method: 'POST', body: b }),

  // 160-Point Used-Car Trade-In Appraisal & Contract Offset
  tradeInSummary: () => req('/trade-in/summary'),
  tradeInAppraisals: (params = {}) => req(`/trade-in/appraisals${buildQuery(params)}`),
  tradeInAppraisal: (id) => req(`/trade-in/appraisals/${id}`),
  createTradeInAppraisal: (b) => req('/trade-in/appraisals', { method: 'POST', body: b }),
  approveTradeInOffer: (id, b) => req(`/trade-in/appraisals/${id}/approve-offer`, { method: 'POST', body: b }),
  offsetTradeInContract: (id, b) => req(`/trade-in/appraisals/${id}/offset-contract`, { method: 'POST', body: b }),
  batchApproveTradeIn: (b) => req('/trade-in/appraisals/batch-approve', { method: 'POST', body: b }),
  tradeInAudit: (id) => req(`/trade-in/appraisals/${id}/audit`),

  // Calculator
  calculatorPresets: (opts = {}) => req('/calculator/presets', opts),
  simulateLoan: (b) => req('/calculator/simulate', { method: 'POST', body: b }),
  simulateLoanStrict: (inputs) => req('/calculator/simulate?strictInput=true', { method: 'POST', body: { strictInputs: inputs }, cache: 'no-store', _vcRefreshRetried: true, redirect: 'error' }),

  // Auth / MiniSSO Session
  authSession: () => req('/api/auth/session'),
  authLogout: () => req('/api/auth/logout', { method: 'POST' }),

  // Exports
  exportExcel: () => downloadBlob('/export/showroom.xlsx', 'MiniShowroom-DuLieu.xlsx'),
  exportPdf: () => downloadBlob('/export/showroom.pdf', 'MiniShowroom-BaoCao.pdf'),
  exportTableExcel: (payload) => downloadPostBlob('/export/table.xlsx', payload, payload?.fileName || 'MiniShowroom-DuLieu.xlsx'),
  exportTablePdf: (payload) => downloadPostBlob('/export/table.pdf', payload, payload?.fileName || 'MiniShowroom-BaoCao.pdf'),
  exportModelQuotePdf: (id, code) => downloadBlob(`/export/models/${id}/quote.pdf`, `bao-gia-lan-banh-${code || id}.pdf`),
  exportDealProposalPdf: (id, code) => downloadBlob(`/export/deals/${id}/proposal.pdf`, `phieu-chot-deal-${code || id}.pdf`),
  exportConversionFunnelExcel: (params) => downloadBlob(`/export/conversion-funnel.xlsx${buildQuery(params)}`, 'MiniShowroom-BaoCaoBI.xlsx'),
  exportConversionFunnelPdf: (params) => downloadBlob(`/export/conversion-funnel.pdf${buildQuery(params)}`, 'MiniShowroom-BaoCaoBI.pdf'),
  exportEnterpriseBiExcel: (params) => downloadBlob(`/export/enterprise-bi.xlsx${buildQuery(params)}`, 'MiniShowroom-EnterpriseBI.xlsx'),
  exportEnterpriseBiPdf: (params) => downloadBlob(`/export/enterprise-bi.pdf${buildQuery(params)}`, 'MiniShowroom-EnterpriseBI.pdf'),
  exportCalculatorExcel: (params) => downloadBlob(`/export/calculator-quote.xlsx${buildQuery(params)}`, 'DuToan-TraGop.xlsx'),
  exportCalculatorPdf: (params) => downloadBlob(`/export/calculator-quote.pdf${buildQuery(params)}`, 'DuToan-TraGop.pdf')
}

export const fmtMoney = (n) => (n ?? 0).toLocaleString('vi-VN') + ' ₫'
export const fmtDate = (s) => s ? new Date(s).toLocaleDateString('vi-VN') : '—'
export const fmtDateTime = (s) => s ? new Date(s).toLocaleString('vi-VN', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit', year: 'numeric' }) : '—'

export const STAGES = ['Mới', 'Đã liên hệ', 'Đã lái thử', 'Đã báo giá', 'Đã đặt cọc', 'Đã giao xe', 'Mất khách']
export const FUNNEL_STAGES = [
  { id: 0, code: 'WalkIn', name: '1. Khách mới đến', css: 'secondary' },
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
