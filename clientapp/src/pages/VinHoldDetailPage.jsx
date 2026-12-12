import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const VIN_STATUS_CSS = {
  InStock: 'success',
  ReadyForDelivery: 'info',
  Reserved: 'warning',
  Allocated: 'primary',
  InPDI: 'info',
  InTransit: 'secondary',
  Delivered: 'dark',
  Damaged: 'danger'
}

const QUOTE_STATUS_CSS = {
  Draft: 'secondary',
  PendingManager: 'warning',
  PendingDirector: 'danger',
  Approved: 'success',
  Rejected: 'dark',
  SentToCustomer: 'info',
  Accepted: 'primary',
  Converted: 'success'
}

async function fetchAllVehicles() {
  const first = await api.mastersList('vehicles', { page: 1, pageSize: 100 })
  const items = [...(first.data?.items || [])]
  const totalPages = first.data?.totalPages || 1
  for (let p = 2; p <= totalPages; p++) {
    const next = await api.mastersList('vehicles', { page: p, pageSize: 100 })
    items.push(...(next.data?.items || []))
  }
  return items
}

function parseHoldExpiryMs(vehicle, audits) {
  if (!vehicle || vehicle.status !== 'Reserved') return null
  // Backend format: "Giữ chỗ 48h đến dd/MM HH:mm"
  const note = String(vehicle.note || '')
  const m = note.match(/(\d{1,2})\/(\d{1,2})(?:\/(\d{4}))?\s+(\d{1,2}):(\d{2})/)
  if (m) {
    const now = new Date()
    const day = Number(m[1])
    const month = Number(m[2]) - 1
    const year = m[3] ? Number(m[3]) : now.getFullYear()
    const hour = Number(m[4])
    const min = Number(m[5])
    const parsed = new Date(year, month, day, hour, min, 0)
    if (!Number.isNaN(parsed.getTime())) return parsed.getTime()
  }
  const reserveAudit = (audits || []).find(a => a.action === 'Reserve48h')
  if (reserveAudit?.createdAt) {
    const t = new Date(reserveAudit.createdAt).getTime()
    if (!Number.isNaN(t)) return t + 48 * 3600 * 1000
  }
  return Date.now() + 48 * 3600 * 1000
}

function formatCountdown(msRemaining) {
  if (msRemaining == null) return '—'
  if (msRemaining <= 0) return 'Đã hết hạn 48h'
  const totalSec = Math.floor(msRemaining / 1000)
  const hrs = Math.floor(totalSec / 3600)
  const mins = Math.floor((totalSec % 3600) / 60)
  const secs = totalSec % 60
  return `${String(hrs).padStart(2, '0')}:${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`
}

export default function VinHoldDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const navigate = useNavigate()

  const [tab, setTab] = useState('specs')
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)

  const [vehicle, setVehicle] = useState(null)
  const [allVehicles, setAllVehicles] = useState([])
  const [deals, setDeals] = useState([])
  const [quotes, setQuotes] = useState([])
  const [consultants, setConsultants] = useState([])
  const [audits, setAudits] = useState([])
  const [nowMs, setNowMs] = useState(() => Date.now())

  // Inline 48h Hold form
  const [holdDealId, setHoldDealId] = useState('')
  const [holdNote, setHoldNote] = useState('')
  const [holdActor, setHoldActor] = useState('Giám đốc SR')

  // Inline Reject Quotation state
  const [rejectQuoteId, setRejectQuoteId] = useState(null)
  const [rejectReason, setRejectReason] = useState('')

  const flash = useCallback((ok, text) => {
    setMsg({ ok, text })
    notify?.(ok, text)
  }, [notify])

  const loadAll = useCallback(async () => {
    setLoading(true)
    setErr('')
    try {
      const [vList, dRes, qRes, cRes] = await Promise.all([
        fetchAllVehicles(),
        api.deals(null, '', 1, 100).catch(() => ({ data: { items: [] } })),
        api.quotations({ page: 1, pageSize: 100 }).catch(() => ({ data: { items: [] } })),
        api.mastersList('consultants', { page: 1, pageSize: 50 }).catch(() => ({ data: { items: [] } }))
      ])
      setAllVehicles(vList)
      const dItems = dRes.data?.items || []
      setDeals(dItems)
      setQuotes(qRes.data?.items || [])
      setConsultants(cRes.data?.items || [])

      const found = vList.find(x => String(x.id) === String(id))
      if (!found) {
        setVehicle(null)
        setErr(`Không tìm thấy hồ sơ xe VIN #${id}.`)
        return
      }
      setVehicle(found)
      setHoldDealId(found.reservedDealId ? String(found.reservedDealId) : '')

      const auditRes = await api.auditLogs({ q: found.vin, page: 1, pageSize: 25 }).catch(() => ({ data: { items: [] } }))
      setAudits(auditRes.data?.items || [])
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoading(false)
    }
  }, [id])

  useEffect(() => {
    loadAll()
  }, [loadAll, orgVersion])

  useEffect(() => {
    const t = setInterval(() => setNowMs(Date.now()), 1000)
    return () => clearInterval(t)
  }, [])

  const linkedDeal = useMemo(() => {
    if (!vehicle) return null
    return deals.find(d =>
      (vehicle.reservedDealId && d.id === vehicle.reservedDealId) ||
      (vehicle.reservedDealCode && d.code === vehicle.reservedDealCode) ||
      (d.vin && d.vin.toUpperCase() === vehicle.vin.toUpperCase())
    ) || null
  }, [vehicle, deals])

  const salesRep = useMemo(() => {
    const name = linkedDeal?.salesPerson || ''
    if (!name) return consultants[0] || null
    return consultants.find(c => c.fullName.toLowerCase() === name.toLowerCase()) || null
  }, [linkedDeal, consultants])

  const approvalQuotes = useMemo(() => {
    if (!vehicle) return []
    return quotes.filter(q =>
      q.modelId === vehicle.modelId ||
      q.approvalStatus === 'PendingManager' ||
      q.approvalStatus === 'PendingDirector' ||
      (q.approvalStatus === 'Draft' && q.discountPct > 5)
    )
  }, [vehicle, quotes])

  const holdExpiryMs = useMemo(() => parseHoldExpiryMs(vehicle, audits), [vehicle, audits])
  const remainingMs = holdExpiryMs != null ? holdExpiryMs - nowMs : null
  const expiryPct = remainingMs != null
    ? Math.max(0, Math.min(100, Math.round((remainingMs / (48 * 3600 * 1000)) * 100)))
    : 0

  const grossMargin = useMemo(() => {
    if (!vehicle) return { amount: 0, pct: 0 }
    const amount = Math.max(0, (vehicle.dealerInvoicePrice || 0) - (vehicle.costPrice || 0))
    const pct = vehicle.dealerInvoicePrice > 0 ? Math.round((amount * 1000) / vehicle.dealerInvoicePrice) / 10 : 0
    return { amount, pct }
  }, [vehicle])

  const ageDays = useMemo(() => {
    if (!vehicle?.arrivalDate) return 0
    const diff = Date.now() - new Date(vehicle.arrivalDate).getTime()
    return Math.max(0, Math.floor(diff / (24 * 3600 * 1000)))
  }, [vehicle])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!vehicle) return { title: 'Chi tiết Giữ chỗ VIN 48h & Duyệt Giảm giá' }
    const payload = {
      title: `Hồ sơ Giữ chỗ VIN 48h & Phê duyệt Giảm giá — ${vehicle.vin}`,
      subtitle: `Xe: ${vehicle.modelName} (${vehicle.exteriorColor}) · Bãi: ${vehicle.branchCode} ${vehicle.warehouseZone} · Trạng thái: ${vehicle.status}`,
      columns: ['Hạng mục', 'Giá trị'],
      rows: [
        ['Số khung VIN', vehicle.vin],
        ['Số máy / Số khung gầm', `${vehicle.engineNo || '—'} / ${vehicle.chassisNo || '—'}`],
        ['Mẫu xe', `${vehicle.modelName} (${vehicle.modelCode})`],
        ['Màu ngoại thất / nội thất', `${vehicle.exteriorColor} / ${vehicle.interiorColor}`],
        ['Chi nhánh / Khu bãi', `${vehicle.branchCode} · ${vehicle.warehouseZone}`],
        ['Ngày về bãi / Tuổi kho', `${fmtDate(vehicle.arrivalDate)} (${ageDays} ngày)`],
        ['Giá vốn / Giá hóa đơn đại lý', `${fmtMoney(vehicle.costPrice)} / ${fmtMoney(vehicle.dealerInvoicePrice)}`],
        ['Biên lợi nhuận gộp', `${fmtMoney(grossMargin.amount)} (${grossMargin.pct}%)`],
        ['Trạng thái kho', vehicle.status],
        ['Deal giữ chỗ', vehicle.reservedDealCode || '—'],
        ['Ghi chú giữ chỗ', vehicle.note || '—']
      ]
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-VinHold-${vehicle.vin}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-VinHold-${vehicle.vin}-${today}.pdf` })
    }
  }, [vehicle, ageDays, grossMargin])

  const handleReserve48h = async (e) => {
    e.preventDefault()
    if (!vehicle) return
    setSaving(true)
    try {
      const res = await api.reserveVin48h(vehicle.id, {
        dealId: holdDealId ? Number(holdDealId) : null,
        note: holdNote || 'Giữ chỗ VIN 48h cho khách chốt cọc',
        actor: holdActor || 'Giám đốc SR'
      })
      flash(true, res.data.msg)
      setHoldNote('')
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleReleaseHold = async () => {
    if (!vehicle) return
    setSaving(true)
    try {
      const res = await api.releaseVinHold(vehicle.id, holdActor || 'Giám đốc SR')
      flash(true, res.data.msg)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleApproveQuote = async (q) => {
    setSaving(true)
    try {
      await api.approveQuotation(q.id, q.approvalTier === 'Director' ? 'Giám đốc Showroom' : 'Trưởng phòng KD')
      flash(true, `Đã phê duyệt giảm giá ${q.discountPct}% cho báo giá ${q.quoteNo}`)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleRequestApproval = async (q) => {
    setSaving(true)
    try {
      await api.requestQuotationApproval(q.id)
      flash(true, `Đã trình duyệt chiết khấu ${q.discountPct}% cho báo giá ${q.quoteNo}`)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleRejectQuote = async (q) => {
    if (!rejectReason.trim()) {
      flash(false, 'Vui lòng nhập lý do từ chối chiết khấu.')
      return
    }
    setSaving(true)
    try {
      await api.rejectQuotation(q.id, rejectReason.trim())
      flash(true, `Đã từ chối báo giá ${q.quoteNo}`)
      setRejectQuoteId(null)
      setRejectReason('')
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  if (loading && !vehicle) return <p className="muted">Đang tải hồ sơ giữ chỗ VIN 48h &amp; phê duyệt giảm giá…</p>
  if (err && !vehicle) {
    return (
      <div data-no-row-detail="true">
        <div className="toolbar">
          <Link to="/vin-hold-approvals" className="btn gray sm">← Quay lại Giữ chỗ VIN &amp; Duyệt Giảm giá</Link>
        </div>
        <Flash msg={{ ok: false, text: err }} />
      </div>
    )
  }
  if (!vehicle) return null

  const openDeals = deals.filter(d => d.status !== 2 && d.status !== 3)
  const pendingApprovalCount = approvalQuotes.filter(q => q.approvalStatus === 'PendingManager' || q.approvalStatus === 'PendingDirector').length

  return (
    <div data-no-row-detail="true">
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/vin-hold-approvals" className="btn gray sm">← Danh sách Giữ xe &amp; Duyệt giá</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/vin-hold-approvals">Giữ xe 48h &amp; Duyệt giảm giá</Link> / <strong>{vehicle.vin}</strong>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>{vehicle.vin} — {vehicle.modelName}</h1>
                <Badge text={vehicle.status} css={VIN_STATUS_CSS[vehicle.status] || 'secondary'} />
                <span className="pill">{vehicle.exteriorColor} · {vehicle.branchCode}</span>
              </div>
            </div>
          </div>
          <div className="actions">
            {allVehicles.length > 1 && (
              <select
                style={{ maxWidth: 230 }}
                aria-label="Chuyển xe VIN"
                value={vehicle.id}
                onChange={e => navigate(`/vin-hold/${e.target.value}`)}
              >
                {allVehicles.filter(v => v.status !== 'Delivered').map(v => (
                  <option key={v.id} value={v.id}>{v.vin} — {v.modelName} ({v.status})</option>
                ))}
              </select>
            )}
            {linkedDeal && (
              <Link className="btn ghost sm" to={`/deals/${linkedDeal.id}`}>Mở Deal {linkedDeal.code} →</Link>
            )}
            {vehicle.status === 'Reserved' && (
              <button type="button" className="btn danger sm" disabled={saving} onClick={handleReleaseHold}>
                Nhả giữ chỗ về Kho
              </button>
            )}
          </div>
        </div>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}
      {msg && <Flash msg={msg} />}

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: vehicle.status === 'Reserved' ? (remainingMs > 0 ? 'var(--warning)' : 'var(--danger)') : 'var(--success)' }}>
            {vehicle.status === 'Reserved' ? formatCountdown(remainingMs) : vehicle.status}
          </div>
          <div className="l">
            {vehicle.status === 'Reserved'
              ? `Hạn giữ chỗ 48h: ${holdExpiryMs ? fmtDateTime(new Date(holdExpiryMs).toISOString()) : '—'}`
              : `PDI kho: ${vehicle.pdiStatus || 'Passed'}`}
          </div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: 'var(--brand)' }}>{fmtMoney(grossMargin.amount)}</div>
          <div className="l">Biên lợi nhuận gộp ({grossMargin.pct}%) · Vốn {fmtMoney(vehicle.costPrice)}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: ageDays > 60 ? 'var(--danger)' : 'var(--ink)' }}>{ageDays} ngày</div>
          <div className="l">Tuổi tồn kho (Về bãi {fmtDate(vehicle.arrivalDate)})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: pendingApprovalCount > 0 ? 'var(--danger)' : 'var(--success)' }}>{pendingApprovalCount}</div>
          <div className="l">Báo giá vượt khung chờ phê duyệt</div>
        </div>
      </div>

      {/* Live 48h Expiry Bar when Reserved */}
      {vehicle.status === 'Reserved' && (
        <div className="card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8, marginBottom: 6 }}>
            <strong>Đồng hồ Giữ chỗ 48 giờ — VIN {vehicle.vin}</strong>
            <span style={{ fontWeight: 700, color: remainingMs > 0 ? 'var(--warning)' : 'var(--danger)' }}>
              {remainingMs > 0 ? `Còn lại ${formatCountdown(remainingMs)} (${expiryPct}%)` : 'Đã quá hạn 48 giờ — Cần gia hạn hoặc nhả kho'}
            </span>
          </div>
          <div style={{ width: '100%', height: 10, borderRadius: 999, background: '#e2e8f0', overflow: 'hidden' }}>
            <div style={{ width: `${expiryPct}%`, height: '100%', background: expiryPct > 25 ? 'var(--warning)' : 'var(--danger)', transition: 'width .4s ease' }} />
          </div>
          <div className="muted" style={{ fontSize: 12, marginTop: 6 }}>{vehicle.note || 'Đang giữ chỗ 48h cho khách hàng tiềm năng.'}</div>
        </div>
      )}

      {/* 3 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'specs'} className={`fp-tab ${tab === 'specs' ? 'active' : ''}`} onClick={() => setTab('specs')}>
          1. Thông số VIN, TVBH &amp; Giữ chỗ 48h
        </button>
        <button type="button" role="tab" aria-selected={tab === 'approvals'} className={`fp-tab ${tab === 'approvals' ? 'active' : ''}`} onClick={() => setTab('approvals')}>
          2. Chuỗi Duyệt Giảm giá &amp; Biên lợi nhuận ({approvalQuotes.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === 'audit'} className={`fp-tab ${tab === 'audit' ? 'active' : ''}`} onClick={() => setTab('audit')}>
          3. Nhật ký Biến động VIN ({audits.length})
        </button>
      </div>

      {/* TAB 1: SPECS, SALES REP & 48H HOLD ACTIONS */}
      {tab === 'specs' && (
        <div className="grid-2">
          <div className="card">
            <h2>Thông số Kỹ thuật &amp; Định giá Kho VIN</h2>
            <dl className="dl">
              <dt>Số khung (VIN)</dt><dd><strong>{vehicle.vin}</strong></dd>
              <dt>Số máy (EngineNo)</dt><dd>{vehicle.engineNo || '—'}</dd>
              <dt>Số khung gầm (Chassis)</dt><dd>{vehicle.chassisNo || '—'}</dd>
              <dt>Mẫu xe</dt><dd><strong>{vehicle.modelName}</strong> ({vehicle.modelCode})</dd>
              <dt>Màu ngoại / nội thất</dt><dd>{vehicle.exteriorColor} / {vehicle.interiorColor}</dd>
              <dt>Năm sản xuất</dt><dd>{vehicle.productionYear}</dd>
              <dt>Chi nhánh / Bãi xe</dt><dd>{vehicle.branchCode} · {vehicle.warehouseZone}</dd>
              <dt>Ngày về bãi</dt><dd>{fmtDate(vehicle.arrivalDate)} ({ageDays} ngày tồn)</dd>
              <dt>Trạng thái PDI</dt><dd><Badge text={vehicle.pdiStatus || 'Passed'} css="success" /></dd>
              <dt>Giá vốn nhập hãng</dt><dd>{fmtMoney(vehicle.costPrice)}</dd>
              <dt>Giá niêm yết / Hóa đơn</dt><dd><strong>{fmtMoney(vehicle.dealerInvoicePrice)}</strong></dd>
              <dt>Biên lợi nhuận gộp</dt><dd><strong style={{ color: 'var(--brand)' }}>{fmtMoney(grossMargin.amount)} ({grossMargin.pct}%)</strong></dd>
              <dt>Thương vụ gắn VIN</dt>
              <dd>{linkedDeal ? <Link to={`/deals/${linkedDeal.id}`}><strong>{linkedDeal.code}</strong> — {linkedDeal.buyerName || linkedDeal.leadName}</Link> : (vehicle.reservedDealCode || 'Chưa gắn thương vụ')}</dd>
              <dt>Ghi chú giữ chỗ</dt><dd>{vehicle.note || '—'}</dd>
            </dl>
          </div>

          <div className="card">
            <h2>TVBH Phụ trách &amp; Điều phối Giữ chỗ 48h</h2>
            <div className="fp-box">
              <h3 style={{ marginTop: 0 }}>Tư vấn Bán hàng &amp; Hạn mức Chiết khấu</h3>
              <dl className="dl">
                <dt>TVBH phụ trách</dt><dd><strong>{linkedDeal?.salesPerson || salesRep?.fullName || 'Chưa phân công'}</strong></dd>
                <dt>Mã nhân viên / Nhóm</dt><dd>{salesRep ? `${salesRep.staffCode} · ${salesRep.teamName}` : '—'}</dd>
                <dt>Liên hệ TVBH</dt><dd>{salesRep?.phone || '—'} {salesRep?.email ? `· ${salesRep.email}` : ''}</dd>
                <dt>Hạn mức tự duyệt CK</dt>
                <dd>
                  <Badge text={`Tối đa ${salesRep?.maxDiscountLimitPct ?? 5}%`} css="info" />
                  <span className="muted" style={{ marginLeft: 6, fontSize: 12 }}>Vượt ngưỡng → TPKD / Giám đốc SR</span>
                </dd>
              </dl>
            </div>

            {vehicle.status !== 'Delivered' && vehicle.status !== 'Damaged' && (
              <form className="fp-box" style={{ marginBottom: 0 }} onSubmit={handleReserve48h}>
                <h3 style={{ marginTop: 0 }}>
                  {vehicle.status === 'Reserved' ? 'Gia hạn Giữ chỗ 48h hoặc Nhả kho' : 'Kích hoạt Giữ chỗ VIN 48 giờ'}
                </h3>
                <Field label="Gắn với Thương vụ (Deal)">
                  <select value={holdDealId} onChange={e => setHoldDealId(e.target.value)}>
                    <option value="">-- Giữ chỗ theo ghi chú khách hàng --</option>
                    {openDeals.map(d => (
                      <option key={d.id} value={d.id}>{d.code} — {d.buyerName || d.leadName} ({d.modelName})</option>
                    ))}
                  </select>
                </Field>
                <Field label="Người duyệt / Thực hiện">
                  <input value={holdActor} onChange={e => setHoldActor(e.target.value)} />
                </Field>
                <Field label="Ghi chú giữ chỗ 48h">
                  <input value={holdNote} onChange={e => setHoldNote(e.target.value)} placeholder="VD: Khách hẹn chuyển cọc 50tr trước 17h ngày mai" />
                </Field>
                <div className="actions" style={{ justifyContent: 'flex-start', marginTop: 12 }}>
                  <button type="submit" className="btn sm" disabled={saving}>
                    {vehicle.status === 'Reserved' ? 'Gia hạn Giữ chỗ +48h' : 'Xác nhận Giữ chỗ 48h'}
                  </button>
                  {vehicle.status === 'Reserved' && (
                    <button type="button" className="btn danger sm" disabled={saving} onClick={handleReleaseHold}>
                      Nhả giữ chỗ về InStock
                    </button>
                  )}
                </div>
              </form>
            )}
          </div>
        </div>
      )}

      {/* TAB 2: DISCOUNT & MARGIN APPROVAL CHAIN */}
      {tab === 'approvals' && (
        <div className="card">
          <h2>Ma trận Thẩm quyền Duyệt Chiết khấu &amp; Bảo vệ Biên lợi nhuận</h2>
          <div className="stage-stepper" style={{ marginBottom: 14 }}>
            <div className="stage-step done">Cấp 1 · TVBH (Auto): CK ≤ 5%</div>
            <div className="stage-step active">Cấp 2 · Trưởng phòng KD (Manager): 5% &lt; CK ≤ 10%</div>
            <div className="stage-step lost">Cấp 3 · Giám đốc Showroom (Director): CK &gt; 10%</div>
          </div>

          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead>
                <tr>
                  <th>Số Báo giá</th>
                  <th>Khách hàng / TVBH</th>
                  <th>Mẫu xe</th>
                  <th className="right">Giá niêm yết</th>
                  <th className="right">Chiết khấu</th>
                  <th className="right">Biên LN sau CK</th>
                  <th>Cấp duyệt</th>
                  <th>Trạng thái</th>
                  <th className="right">Phê duyệt</th>
                </tr>
              </thead>
              <tbody>
                {approvalQuotes.map(q => {
                  const estCost = q.modelId === vehicle.modelId && vehicle.costPrice > 0
                    ? vehicle.costPrice
                    : Math.round((q.vehicleListPrice || 0) * 0.88)
                  const netMargin = Math.max(0, (q.vehicleListPrice || 0) - (q.discountAmount || 0) - estCost)
                  const canApprove = q.approvalStatus === 'PendingManager' || q.approvalStatus === 'PendingDirector'
                  const canRequest = q.approvalStatus === 'Draft' && q.discountPct > 5
                  return (
                    <React.Fragment key={q.id}>
                      <tr style={{ cursor: 'pointer' }} onClick={() => navigate(`/quotations/${q.id}`)}>
                        <td><Link to={`/quotations/${q.id}`} onClick={e => e.stopPropagation()}><strong>{q.quoteNo}</strong></Link></td>
                        <td><strong>{q.customerName}</strong><div className="muted" style={{ fontSize: 11 }}>{q.salesPerson || 'TVBH'} · {q.customerPhone}</div></td>
                        <td>{q.modelName}</td>
                        <td className="right">{fmtMoney(q.vehicleListPrice)}</td>
                        <td className="right"><Badge text={`${q.discountPct}% (${fmtMoney(q.discountAmount)})`} css={q.discountPct > 10 ? 'danger' : q.discountPct > 5 ? 'warning' : 'info'} /></td>
                        <td className="right"><strong style={{ color: netMargin > 0 ? 'var(--brand)' : 'var(--danger)' }}>{fmtMoney(netMargin)}</strong></td>
                        <td><Badge text={q.approvalTier} css={q.approvalTier === 'Director' ? 'danger' : 'warning'} /></td>
                        <td><Badge text={q.approvalStatus} css={QUOTE_STATUS_CSS[q.approvalStatus] || 'secondary'} /></td>
                        <td className="right" onClick={e => e.stopPropagation()}>
                          <div className="actions">
                            <Link className="btn ghost xs" to={`/quotations/${q.id}`}>Chi tiết →</Link>
                            {canRequest && (
                              <button type="button" className="btn warn xs" disabled={saving} onClick={() => handleRequestApproval(q)}>Trình duyệt</button>
                            )}
                            {canApprove && (
                              <>
                                <button type="button" className="btn teal xs" disabled={saving} onClick={() => handleApproveQuote(q)}>Duyệt</button>
                                <button type="button" className="btn danger xs" disabled={saving} onClick={() => { setRejectQuoteId(rejectQuoteId === q.id ? null : q.id); setRejectReason('') }}>
                                  Từ chối
                                </button>
                              </>
                            )}
                          </div>
                        </td>
                      </tr>
                      {rejectQuoteId === q.id && (
                        <tr>
                          <td colSpan={9} style={{ background: '#fef2f2' }}>
                            <div className="row" style={{ alignItems: 'flex-end' }}>
                              <Field label={`Nhập lý do từ chối báo giá ${q.quoteNo} *`}>
                                <input value={rejectReason} onChange={e => setRejectReason(e.target.value)} placeholder="VD: Chiết khấu vượt trần biên lợi nhuận tháng..." />
                              </Field>
                              <div className="actions" style={{ flex: 'none' }}>
                                <button type="button" className="btn gray xs" onClick={() => setRejectQuoteId(null)}>Hủy</button>
                                <button type="button" className="btn danger xs" disabled={saving} onClick={() => handleRejectQuote(q)}>Xác nhận Từ chối</button>
                              </div>
                            </div>
                          </td>
                        </tr>
                      )}
                    </React.Fragment>
                  )
                })}
                {approvalQuotes.length === 0 && (
                  <tr><td colSpan={9} className="muted" style={{ padding: 18 }}>Không có báo giá liên quan hoặc đang chờ phê duyệt giảm giá.</td></tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* TAB 3: AUDIT LOGS */}
      {tab === 'audit' && (
        <div className="card">
          <h2>Nhật ký Biến động VIN {vehicle.vin} ({audits.length})</h2>
          <div className="table-wrap" style={{ marginBottom: 0 }}>
            <table>
              <thead>
                <tr>
                  <th>Thời gian</th>
                  <th>Hành động</th>
                  <th>Từ → Đến</th>
                  <th>Người thực hiện</th>
                  <th>Chi tiết</th>
                </tr>
              </thead>
              <tbody>
                {audits.map(a => (
                  <tr key={a.id}>
                    <td style={{ whiteSpace: 'nowrap' }}>{fmtDateTime(a.createdAt)}</td>
                    <td><span className="pill">{a.action}</span></td>
                    <td>{a.fromState || '—'} → {a.toState || '—'}</td>
                    <td>{a.actor}</td>
                    <td>{a.detail}</td>
                  </tr>
                ))}
                {audits.length === 0 && (
                  <tr><td colSpan={5} className="muted" style={{ padding: 18 }}>Chưa ghi nhận nhật ký biến động cho VIN này.</td></tr>
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  )
}
