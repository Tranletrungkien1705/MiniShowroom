import React, { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDate, fmtMoney } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import { VinaAvatar } from '../vinacore-ui/components/VinaImageUploader.jsx'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const STATUS_BADGE = {
  Draft: 'secondary', PendingManager: 'warning', PendingDirector: 'danger',
  Approved: 'success', Rejected: 'dark', SentToCustomer: 'info', Accepted: 'primary', Converted: 'success'
}

export default function QuotationDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const isNew = !id || id === 'new'
  const navigate = useNavigate()

  const [tab, setTab] = useState('config')
  const [loading, setLoading] = useState(!isNew)
  const [saving, setSaving] = useState(false)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)

  const [quote, setQuote] = useState(null)
  const [leads, setLeads] = useState([])
  const [models, setModels] = useState([])
  const [provinces, setProvinces] = useState([])
  const [banks, setBanks] = useState([])

  // Create form (/quotations/new)
  const [form, setForm] = useState({
    leadId: '',
    modelId: '',
    discountAmount: 15000000,
    accessoriesAmount: 10000000,
    provinceCode: 'HN',
    branchCode: 'SR-HN-01',
    salesPerson: 'Sale Hoa',
    note: ''
  })

  // Tab 3: Installment simulator state
  const [loanOpt, setLoanOpt] = useState({ downPct: 20, termMonths: 60, ratePct: 7.9, bankCode: '' })

  // Tab 4: Inline reject state
  const [showReject, setShowReject] = useState(false)
  const [rejectReason, setRejectReason] = useState('')

  const flash = (ok, text) => { setMsg({ ok, text }); notify(ok, text) }

  const loadMasters = useCallback(async () => {
    const [lRes, mRes, pRes, bRes] = await Promise.all([
      api.leads(null, '', null).catch(() => ({ data: [] })),
      api.models(true).catch(() => ({ data: [] })),
      api.calculatorPresets().catch(() => ({ data: { provinces: [] } })),
      api.mastersList('banks', { page: 1, pageSize: 30 }).catch(() => ({ data: { items: [] } }))
    ])
    const lList = Array.isArray(lRes.data) ? lRes.data : (lRes.data?.items || [])
    const mList = mRes.data || []
    setLeads(lList)
    setModels(mList)
    setProvinces(pRes.data?.provinces || [])
    setBanks(bRes.data?.items || [])
    if (isNew) {
      setForm(f => ({
        ...f,
        leadId: f.leadId || lList[0]?.id || '',
        modelId: f.modelId || mList[0]?.id || ''
      }))
    }
  }, [isNew])

  const loadQuote = useCallback(async () => {
    if (isNew || !id) return
    setLoading(true); setErr('')
    try {
      const r = await api.quotation(id)
      setQuote(r.data)
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoading(false)
    }
  }, [id, isNew])

  useEffect(() => {
    loadMasters()
    if (!isNew) loadQuote()
  }, [isNew, loadMasters, loadQuote, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!quote) return { title: 'Lập Báo giá Lăn bánh mới' }
    const payload = {
      title: `Chi tiết Báo giá Lăn bánh ${quote.quoteNo}`,
      subtitle: `KH: ${quote.customerName} (${quote.customerPhone}) · Xe: ${quote.modelName} · CK ${quote.discountPct}%`,
      columns: ['Hạng mục', 'Giá trị'],
      rows: [
        ['Số Báo giá', quote.quoteNo],
        ['Khách hàng', `${quote.customerName} · ${quote.customerPhone}`],
        ['Mẫu xe', quote.modelName],
        ['Giá niêm yết', fmtMoney(quote.vehicleListPrice)],
        ['Chiết khấu', `${quote.discountPct}% (${fmtMoney(quote.discountAmount)})`],
        ['Phụ kiện 3S', fmtMoney(quote.accessoriesAmount)],
        ['Tổng dự toán lăn bánh', fmtMoney(quote.rollingEstimateTotal)],
        ['Cấp duyệt / Trạng thái', `${quote.approvalTier} · ${quote.approvalStatus}`],
        ['Hiệu lực đến', fmtDate(quote.validUntil)]
      ]
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BaoGia-${quote.quoteNo}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BaoGia-${quote.quoteNo}-${today}.pdf` })
    }
  }, [quote])

  const handleCreate = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      const r = await api.createQuotation({
        ...form,
        leadId: Number(form.leadId),
        modelId: Number(form.modelId),
        discountAmount: Number(form.discountAmount) || 0,
        accessoriesAmount: Number(form.accessoriesAmount) || 0
      })
      notify(true, `Đã lập Báo giá ${r.data.quoteNo} (CK ${r.data.discountPct}% · Cấp duyệt: ${r.data.approvalTier})`)
      navigate(`/quotations/${r.data.id}`)
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const doAction = async (fn, text) => {
    setSaving(true)
    try {
      const res = await fn()
      flash(true, text)
      if (res?.data?.dealId) {
        navigate(`/deals/${res.data.dealId}`)
        return
      }
      loadQuote()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleReject = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      await api.rejectQuotation(quote.id, rejectReason)
      flash(true, `Đã từ chối báo giá ${quote.quoteNo}`)
      setShowReject(false); setRejectReason('')
      loadQuote()
    } catch (ex) { flash(false, ex.message) }
    finally { setSaving(false) }
  }

  // CREATE MODE (/quotations/new)
  if (isNew) {
    const selModel = models.find(m => m.id === Number(form.modelId))
    const prov = provinces.find(p => p.code === form.provinceCode) || { registrationRate: 0.12, plateFee: 20000000, name: 'Hà Nội' }
    const listPrice = Number(selModel?.listPrice || 0)
    const disc = Number(form.discountAmount || 0)
    const acc = Number(form.accessoriesAmount || 0)
    const discPct = listPrice > 0 ? ((disc * 100) / listPrice) : 0
    const isEv = (selModel?.fuelType || '').toLowerCase().includes('điện') || (selModel?.fuelType || '').toLowerCase().includes('bev')
    const lptbRate = isEv ? 0 : (prov.registrationRate ?? 0.10)
    const lptb = Math.round(listPrice * lptbRate)
    const plateFee = prov.plateFee ?? 20000000
    const insFee = Math.round(listPrice * 0.014) + 340000 + 1560000 + 480700
    const totalRolling = Math.max(0, listPrice - disc) + lptb + plateFee + insFee + acc

    return (
      <div className="card">
        <div className="fp-head">
          <div className="fp-head-left">
            <Link to="/quotations" className="btn gray sm">← Quay lại</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}><Link to="/quotations">Báo giá Lăn bánh</Link> / Tạo mới</div>
              <h1 style={{ margin: 0 }}>Lập Báo giá Lăn bánh &amp; Kiểm soát Chiết khấu (&gt;5% / &gt;10%)</h1>
            </div>
          </div>
        </div>

        <Flash msg={msg} />
        <form onSubmit={handleCreate}>
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>1. Cấu hình Khách hàng, Mẫu xe &amp; Ưu đãi</h3>
              <Field label="Khách hàng Lead *">
                <select required value={form.leadId} onChange={e => setForm({ ...form, leadId: e.target.value })}>
                  <option value="">-- Chọn khách hàng --</option>
                  {leads.map(l => <option key={l.id} value={l.id}>{l.code} — {l.name} ({l.phone})</option>)}
                </select>
              </Field>
              <Field label="Mẫu xe *">
                <select required value={form.modelId} onChange={e => setForm({ ...form, modelId: e.target.value })}>
                  <option value="">-- Chọn mẫu xe --</option>
                  {models.map(m => <option key={m.id} value={m.id}>{m.code} — {m.name} ({fmtMoney(m.listPrice)})</option>)}
                </select>
              </Field>
              {selModel && (
                <div style={{ display: 'flex', alignItems: 'center', gap: 10, margin: '8px 0', padding: 8, background: '#fff', borderRadius: 8, border: '1px solid var(--line)' }}>
                  <VinaAvatar src={selModel.imageUrl} name={selModel.name} size={48} shape="rounded" />
                  <div>
                    <strong>{selModel.name}</strong>
                    <div className="muted" style={{ fontSize: 12 }}>{selModel.code} · {selModel.fuelType || 'Xăng'} · {fmtMoney(selModel.listPrice)}</div>
                  </div>
                </div>
              )}
              <div className="row">
                <Field label="Chiết khấu đề xuất (đ)"><input type="number" min={0} value={form.discountAmount} onChange={e => setForm({ ...form, discountAmount: e.target.value })} /></Field>
                <Field label="Gói phụ kiện 3S (đ)"><input type="number" min={0} value={form.accessoriesAmount} onChange={e => setForm({ ...form, accessoriesAmount: e.target.value })} /></Field>
              </div>
              <div className="row">
                <Field label="Tỉnh/TP đăng ký">
                  <select value={form.provinceCode} onChange={e => setForm({ ...form, provinceCode: e.target.value })}>
                    {provinces.length === 0 && <option value="HN">Hà Nội (HN)</option>}
                    {provinces.map(p => <option key={p.code} value={p.code}>{p.name} ({p.code})</option>)}
                  </select>
                </Field>
                <Field label="Chi nhánh"><input value={form.branchCode} onChange={e => setForm({ ...form, branchCode: e.target.value })} /></Field>
                <Field label="TVBH"><input value={form.salesPerson} onChange={e => setForm({ ...form, salesPerson: e.target.value })} /></Field>
              </div>
              <Field label="Ghi chú báo giá"><input value={form.note} onChange={e => setForm({ ...form, note: e.target.value })} placeholder="Điều kiện giao xe, ưu đãi phụ kiện..." /></Field>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>2. Dự toán Lăn bánh &amp; Ngưỡng Phê duyệt</h3>
              <dl className="dl">
                <dt>Giá niêm yết</dt><dd className="right">{fmtMoney(listPrice)}</dd>
                <dt>Chiết khấu ({discPct.toFixed(2)}%)</dt><dd className="right">-{fmtMoney(disc)}</dd>
                <dt>LPTB ({Math.round(lptbRate * 100)}%)</dt><dd className="right">{fmtMoney(lptb)}</dd>
                <dt>Phí biển ({prov.name})</dt><dd className="right">{fmtMoney(plateFee)}</dd>
                <dt>BH + Đăng kiểm + ĐB</dt><dd className="right">{fmtMoney(insFee)}</dd>
                <dt>Phụ kiện 3S</dt><dd className="right">{fmtMoney(acc)}</dd>
                <dt style={{ fontWeight: 700 }}>TỔNG LĂN BÁNH</dt><dd className="right" style={{ fontWeight: 800, fontSize: 16, color: 'var(--brand)' }}>{fmtMoney(totalRolling)}</dd>
              </dl>
              {discPct > 5 && (
                <div className="flash err" style={{ marginTop: 10 }}>
                  Chiết khấu <strong>{discPct.toFixed(2)}%</strong> vượt ngưỡng 5% — Báo giá sẽ yêu cầu{' '}
                  <strong>{discPct > 10 ? 'Giám đốc Showroom (>10%)' : 'Trưởng phòng KD (>5%)'}</strong> phê duyệt trước khi chốt Deal!
                </div>
              )}
              <div className="actions" style={{ marginTop: 16 }}>
                <Link to="/quotations" className="btn gray sm">Hủy</Link>
                <button type="submit" className="btn sm" disabled={saving}>{saving ? 'Đang lưu…' : 'Tạo Báo giá Lăn bánh →'}</button>
              </div>
            </div>
          </div>
        </form>
      </div>
    )
  }

  if (loading && !quote) return <p className="muted">Đang tải chi tiết báo giá…</p>
  if (err && !quote) return <Flash msg={{ ok: false, text: err }} />
  if (!quote) return <div className="card"><Link to="/quotations" className="btn gray sm">← Quay lại</Link><p className="muted">Không tìm thấy báo giá.</p></div>

  // Rolling breakdown & loan calculation for existing quotation
  const qModel = models.find(m => m.id === quote.modelId || m.name === quote.modelName)
  const prov = provinces.find(p => p.code === quote.provinceCode) || { registrationRate: quote.provinceCode === 'HN' ? 0.12 : 0.10, plateFee: (quote.provinceCode === 'HN' || quote.provinceCode === 'HCM') ? 20000000 : 1000000, name: quote.provinceCode || 'HN' }
  const isEv = (quote.modelFuelType || qModel?.fuelType || '').toLowerCase().includes('điện') || (quote.modelFuelType || qModel?.fuelType || '').toLowerCase().includes('bev')
  const lptbRate = isEv ? 0 : (prov.registrationRate ?? 0.10)
  const listPrice = Number(quote.vehicleListPrice || 0)
  const discAmt = Number(quote.discountAmount || 0)
  const finalVehiclePrice = Math.max(0, listPrice - discAmt)
  const vatExtracted = Math.round(finalVehiclePrice * 0.10 / 1.10)
  const lptb = Math.round(listPrice * lptbRate)
  const plateFee = prov.plateFee ?? 20000000
  const insFee = Math.round(listPrice * 0.014) + 340000 + 1560000 + ((quote.modelSeats || 5) >= 6 ? 873400 : 480700)
  const rollingTotal = Number(quote.rollingEstimateTotal || (finalVehiclePrice + lptb + plateFee + insFee + Number(quote.accessoriesAmount || 0)))

  const downPayment = Math.round(rollingTotal * (loanOpt.downPct / 100))
  const loanPrincipal = Math.max(0, rollingTotal - downPayment)
  const monthlyRate = loanOpt.ratePct / 100 / 12
  const monthlyInstallment = loanOpt.termMonths > 0 && monthlyRate > 0
    ? Math.round((loanPrincipal * monthlyRate * Math.pow(1 + monthlyRate, loanOpt.termMonths)) / (Math.pow(1 + monthlyRate, loanOpt.termMonths) - 1))
    : Math.round(loanPrincipal / Math.max(1, loanOpt.termMonths))
  const totalInterest = Math.max(0, monthlyInstallment * loanOpt.termMonths - loanPrincipal)

  return (
    <>
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/quotations" className="btn gray sm">← Quay lại</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}><Link to="/quotations">Báo giá Lăn bánh</Link> / <strong>{quote.quoteNo}</strong></div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>Báo giá {quote.quoteNo} — {quote.customerName}</h1>
                <Badge text={quote.approvalStatus} css={STATUS_BADGE[quote.approvalStatus] || 'secondary'} />
                <span className="pill">{quote.approvalTier}</span>
              </div>
            </div>
          </div>
          <div className="actions">
            {quote.modelId && (
              <button type="button" className="btn ghost sm" onClick={() => api.exportModelQuotePdf(quote.modelId, quote.modelCode || quote.quoteNo).catch(e => flash(false, e.message))}>
                In Báo giá Mẫu (.pdf)
              </button>
            )}
            {quote.convertedDealId && (
              <Link className="btn teal sm" to={`/deals/${quote.convertedDealId}`}>Mở Deal đã chốt →</Link>
            )}
          </div>
        </div>
      </div>

      <Flash msg={msg} />

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19 }}>{fmtMoney(quote.vehicleListPrice)}</div>
          <div className="l">Giá xe niêm yết ({quote.modelName})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: quote.discountPct > 10 ? 'var(--danger)' : quote.discountPct > 5 ? 'var(--warning)' : 'var(--brand)' }}>
            {quote.discountPct}%
          </div>
          <div className="l">Chiết khấu: {fmtMoney(quote.discountAmount)}</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: 'var(--brand)' }}>{fmtMoney(rollingTotal)}</div>
          <div className="l">Tổng dự toán lăn bánh ({quote.provinceCode || 'HN'})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 16 }}>{fmtDate(quote.validUntil)}</div>
          <div className="l">Cấp duyệt: {quote.approvalTier} · TVBH: {quote.salesPerson || '—'}</div>
        </div>
      </div>

      {/* 4 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'config'} className={`fp-tab ${tab === 'config' ? 'active' : ''}`} onClick={() => setTab('config')}>
          1. Cấu hình Xe &amp; Phụ kiện
        </button>
        <button type="button" role="tab" aria-selected={tab === 'rolling'} className={`fp-tab ${tab === 'rolling' ? 'active' : ''}`} onClick={() => setTab('rolling')}>
          2. Dự toán Lăn bánh
        </button>
        <button type="button" role="tab" aria-selected={tab === 'loan'} className={`fp-tab ${tab === 'loan' ? 'active' : ''}`} onClick={() => setTab('loan')}>
          3. Phương án Trả góp NH
        </button>
        <button type="button" role="tab" aria-selected={tab === 'approval'} className={`fp-tab ${tab === 'approval' ? 'active' : ''}`} onClick={() => setTab('approval')}>
          4. Phê duyệt Chiết khấu
        </button>
      </div>

      {/* TAB 1: CONFIG & ACCESSORIES */}
      {tab === 'config' && (
        <div className="card">
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Cấu hình Xe chào bán</h3>
              <div style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 12 }}>
                <VinaAvatar src={quote.modelImageUrl || qModel?.imageUrl} name={quote.modelName} size={64} shape="rounded" />
                <div>
                  <strong style={{ fontSize: 15 }}>{quote.modelName}</strong>
                  <div className="muted">{quote.modelCode || qModel?.code || '—'} · {quote.modelFuelType || qModel?.fuelType || 'Xăng/Hybrid'} · {quote.modelSeats || 5} chỗ</div>
                </div>
              </div>
              <dl className="dl">
                <dt>Giá niêm yết</dt><dd>{fmtMoney(quote.vehicleListPrice)}</dd>
                <dt>Chiết khấu đề xuất</dt><dd>{fmtMoney(quote.discountAmount)} ({quote.discountPct}%)</dd>
                <dt>Gói phụ kiện 3S</dt><dd>{fmtMoney(quote.accessoriesAmount)}</dd>
                <dt>Tỉnh/TP đăng ký</dt><dd>{quote.provinceCode || 'HN'}</dd>
              </dl>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Thông tin Khách hàng &amp; Showroom</h3>
              <dl className="dl">
                <dt>Khách hàng</dt><dd><Link to={`/leads/${quote.leadId}`}><strong>{quote.customerName}</strong></Link></dd>
                <dt>Số điện thoại</dt><dd>{quote.customerPhone || '—'}</dd>
                <dt>Chi nhánh</dt><dd>{quote.branchCode || 'SR-HN-01'}</dd>
                <dt>TVBH phụ trách</dt><dd>{quote.salesPerson || '—'}</dd>
                <dt>Hiệu lực báo giá</dt><dd>{fmtDate(quote.validUntil)}</dd>
                <dt>Ghi chú</dt><dd>{quote.note || '—'}</dd>
              </dl>
            </div>
          </div>
        </div>
      )}

      {/* TAB 2: ROLLING PRICE ESTIMATE */}
      {tab === 'rolling' && (
        <div className="card">
          <h3 style={{ marginTop: 0 }}>Bảng Dự toán Chi phí Lăn bánh VN 2026 ({prov.name})</h3>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Hạng mục chi phí</th><th>Căn cứ tính</th><th className="right">Số tiền (VNĐ)</th></tr></thead>
              <tbody>
                <tr><td><strong>Giá xe niêm yết (đã gồm VAT)</strong></td><td>Bảng giá chính hãng</td><td className="right">{fmtMoney(listPrice)}</td></tr>
                <tr><td>Chiết khấu / Ưu đãi</td><td>{quote.discountPct}% giá niêm yết</td><td className="right" style={{ color: 'var(--danger)' }}>-{fmtMoney(discAmt)}</td></tr>
                <tr><td>Giá xe sau chiết khấu</td><td>VAT tách ra: {fmtMoney(vatExtracted)}</td><td className="right"><strong>{fmtMoney(finalVehiclePrice)}</strong></td></tr>
                <tr><td>Lệ phí trước bạ (LPTB)</td><td>{isEv ? '0% (Xe điện BEV)' : `${Math.round(lptbRate * 100)}% theo biểu thuế ${prov.name}`}</td><td className="right">{fmtMoney(lptb)}</td></tr>
                <tr><td>Phí cấp biển số</td><td>Khu vực {prov.name}</td><td className="right">{fmtMoney(plateFee)}</td></tr>
                <tr><td>Bảo hiểm Vật chất, TNDS, Đăng kiểm &amp; Đường bộ</td><td>1.4% BHVC + phí cố định nhà nước</td><td className="right">{fmtMoney(insFee)}</td></tr>
                <tr><td>Gói Phụ kiện 3S lắp thêm</td><td>Theo đề xuất TVBH</td><td className="right">{fmtMoney(quote.accessoriesAmount)}</td></tr>
                <tr style={{ background: 'var(--brand-soft)' }}>
                  <td colSpan={2}><strong>TỔNG DỰ TOÁN CHI PHÍ LĂN BÁNH</strong></td>
                  <td className="right"><strong style={{ fontSize: 16, color: 'var(--brand)' }}>{fmtMoney(rollingTotal)}</strong></td>
                </tr>
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* TAB 3: BANK INSTALLMENT PLAN */}
      {tab === 'loan' && (
        <div className="card">
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Thông số Phương án Trả góp Ngân hàng</h3>
              <Field label="Chọn Ngân hàng Đối tác">
                <select value={loanOpt.bankCode} onChange={e => {
                  const b = banks.find(x => x.bankCode === e.target.value)
                  setLoanOpt(p => ({ ...p, bankCode: e.target.value, ratePct: b?.preferentialRate || b?.interestRate || p.ratePct }))
                }}>
                  <option value="">Tùy chỉnh lãi suất ({loanOpt.ratePct}%/năm)</option>
                  {banks.map(b => <option key={b.id || b.bankCode} value={b.bankCode}>{b.bankName} ({b.preferentialRate || b.interestRate || 7.9}%/năm)</option>)}
                </select>
              </Field>
              <div className="row">
                <Field label="Tỷ lệ trả trước (%)"><input type="number" min={15} max={85} value={loanOpt.downPct} onChange={e => setLoanOpt({ ...loanOpt, downPct: Number(e.target.value) })} /></Field>
                <Field label="Kỳ hạn vay (tháng)"><input type="number" min={12} max={96} step={12} value={loanOpt.termMonths} onChange={e => setLoanOpt({ ...loanOpt, termMonths: Number(e.target.value) })} /></Field>
                <Field label="Lãi suất (%/năm)"><input type="number" step="0.1" value={loanOpt.ratePct} onChange={e => setLoanOpt({ ...loanOpt, ratePct: Number(e.target.value) })} /></Field>
              </div>
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3 style={{ marginTop: 0 }}>Kết quả Ước tính Trả góp</h3>
              <dl className="dl">
                <dt>Tổng lăn bánh</dt><dd className="right"><strong>{fmtMoney(rollingTotal)}</strong></dd>
                <dt>Trả trước ({loanOpt.downPct}%)</dt><dd className="right">{fmtMoney(downPayment)}</dd>
                <dt>Số tiền vay NH ({100 - loanOpt.downPct}%)</dt><dd className="right"><strong>{fmtMoney(loanPrincipal)}</strong></dd>
                <dt>Trả góp bình quân / tháng</dt><dd className="right" style={{ fontSize: 16, fontWeight: 800, color: 'var(--brand)' }}>{fmtMoney(monthlyInstallment)} / tháng</dd>
                <dt>Tổng tiền lãi ước tính ({loanOpt.termMonths}T)</dt><dd className="right">{fmtMoney(totalInterest)}</dd>
              </dl>
            </div>
          </div>
        </div>
      )}

      {/* TAB 4: DISCOUNT APPROVAL */}
      {tab === 'approval' && (
        <div className="card">
          <div className={`flash ${quote.discountPct > 5 && quote.approvalStatus !== 'Approved' && quote.approvalStatus !== 'Converted' ? 'err' : 'ok'}`}>
            Mức chiết khấu: <strong>{quote.discountPct}%</strong> ({fmtMoney(quote.discountAmount)}) · Cấp thẩm quyền: <strong>{quote.approvalTier}</strong> · Trạng thái: <strong>{quote.approvalStatus}</strong>
          </div>

          <dl className="dl" style={{ marginBottom: 14 }}>
            <dt>Quy tắc kiểm soát</dt><dd>≤5% Tự duyệt · &gt;5% Trưởng phòng KD · &gt;10% Giám đốc Showroom</dd>
            <dt>Người phê duyệt</dt><dd>{quote.approvedBy || '—'}</dd>
            <dt>Lý do từ chối</dt><dd style={{ color: quote.rejectReason ? 'var(--danger)' : undefined }}>{quote.rejectReason || '—'}</dd>
            <dt>Thương vụ đã chốt</dt><dd>{quote.convertedDealId ? <Link to={`/deals/${quote.convertedDealId}`}>Deal #{quote.convertedDealId} →</Link> : 'Chưa chốt thành Deal'}</dd>
          </dl>

          <div className="actions" style={{ justifyContent: 'flex-start' }}>
            {quote.approvalStatus === 'Draft' && (
              <button type="button" className="btn warn sm" disabled={saving} onClick={() => doAction(() => api.requestQuotationApproval(quote.id), `Đã trình duyệt báo giá ${quote.quoteNo}`)}>
                Trình duyệt Chiết khấu
              </button>
            )}
            {(quote.approvalStatus === 'PendingManager' || quote.approvalStatus === 'PendingDirector') && (
              <>
                <button type="button" className="btn sm" disabled={saving} onClick={() => doAction(() => api.approveQuotation(quote.id, 'Giám đốc Showroom'), `Đã phê duyệt ${quote.quoteNo}`)}>
                  Phê duyệt Chiết khấu
                </button>
                <button type="button" className="btn danger sm" onClick={() => setShowReject(v => !v)}>
                  Từ chối Chiết khấu
                </button>
              </>
            )}
            {quote.approvalStatus === 'Approved' && (
              <button type="button" className="btn ghost sm" disabled={saving} onClick={() => doAction(() => api.sendQuotation(quote.id), `Đã gửi báo giá ${quote.quoteNo} cho KH`)}>
                Gửi Khách hàng
              </button>
            )}
            {(quote.approvalStatus === 'Approved' || quote.approvalStatus === 'SentToCustomer' || quote.approvalStatus === 'Accepted') && (
              <button type="button" className="btn teal sm" disabled={saving} onClick={() => doAction(() => api.convertQuotationToDeal(quote.id), `Đã chốt Deal từ ${quote.quoteNo}`)}>
                Chốt thành Thương vụ (Deal) →
              </button>
            )}
          </div>

          {showReject && (
            <form className="fp-danger-box" onSubmit={handleReject}>
              <Field label="Lý do từ chối chiết khấu *">
                <textarea required rows={3} value={rejectReason} onChange={e => setRejectReason(e.target.value)} placeholder="VD: Chiết khấu vượt trần biên lợi nhuận tháng..." />
              </Field>
              <div className="actions" style={{ marginTop: 10 }}>
                <button type="button" className="btn gray xs" onClick={() => setShowReject(false)}>Hủy</button>
                <button type="submit" className="btn danger xs" disabled={saving}>Xác nhận Từ chối</button>
              </div>
            </form>
          )}
        </div>
      )}
    </>
  )
}
