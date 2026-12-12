import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function PlateRegistrationDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const navigate = useNavigate()

  const [tab, setTab] = useState('fees')
  const [loading, setLoading] = useState(true)
  const [saving, setSaving] = useState(false)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)

  const [deal, setDeal] = useState(null)
  const [allDeals, setAllDeals] = useState([])
  const [handover, setHandover] = useState(null)
  const [payments, setPayments] = useState([])
  const [taxRules, setTaxRules] = useState([])
  const [audits, setAudits] = useState([])

  // Plate & E-Invoice form
  const [plateForm, setPlateForm] = useState({ licensePlate: '', einvoiceNo: '', actor: 'Kế toán Showroom' })
  // Vehicle identity form
  const [vinForm, setVinForm] = useState({ vin: '', engineNo: '', chassisNo: '', color: '' })
  // Step checklist (Inspection / Tax / Plate / Cavet)
  const [regSteps, setRegSteps] = useState({ taxPaid: false, inspected: false, cavetReceived: false })

  const flash = useCallback((ok, text) => {
    setMsg({ ok, text })
    notify?.(ok, text)
  }, [notify])

  const loadAll = useCallback(async () => {
    setLoading(true)
    setErr('')
    try {
      const [dealRes, listRes, hcRes, payRes, taxRes] = await Promise.all([
        api.deal(id),
        api.deals(null, '', 1, 100).catch(() => ({ data: { items: [] } })),
        api.getHandover(id).catch(() => ({ data: null })),
        api.dealPayments(id).catch(() => ({ data: [] })),
        api.mastersList('tax-rules', { page: 1, pageSize: 50 }).catch(() => ({ data: { items: [] } }))
      ])
      const d = dealRes.data
      setDeal(d)
      setAllDeals((listRes.data?.items || []).filter(x => x.status !== 3))
      setHandover(hcRes.data || null)
      setPayments(Array.isArray(payRes.data) ? payRes.data : [])
      setTaxRules(taxRes.data?.items || [])

      setPlateForm({
        licensePlate: d.licensePlate || '',
        einvoiceNo: d.einvoiceNo || hcRes.data?.einvoiceNo || `HD-${d.code}`,
        actor: 'Kế toán Showroom'
      })
      setVinForm({
        vin: d.vin || '',
        engineNo: d.engineNo || '',
        chassisNo: d.chassisNo || '',
        color: d.color || ''
      })
      setRegSteps(prev => ({
        taxPaid: prev.taxPaid || Boolean(d.einvoiceNo || hcRes.data?.einvoiceIssued),
        inspected: prev.inspected || Boolean(d.licensePlate) || (hcRes.data?.pdiPassedCount >= 12),
        cavetReceived: prev.cavetReceived || d.status === 2
      }))

      if (d?.code) {
        api.auditLogs({ q: d.code, page: 1, pageSize: 20 })
          .then(r => setAudits(r.data?.items || []))
          .catch(() => setAudits([]))
      }
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoading(false)
    }
  }, [id])

  useEffect(() => {
    loadAll()
  }, [loadAll, orgVersion])

  const matchedRule = useMemo(() => {
    if (!deal) return null
    const prov = (deal.provinceCode || 'HN').toUpperCase()
    return taxRules.find(r => (r.provinceCode || '').toUpperCase() === prov) || null
  }, [deal, taxRules])

  const totalTaxAndPlate = useMemo(() => {
    if (!deal) return 0
    return (deal.registrationFee || 0) + (deal.plateFee || 0)
  }, [deal])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!deal) return { title: 'Chi tiết Thanh toán & Đăng ký Biển số TT79' }
    const payload = {
      title: `Hồ sơ Đăng ký Biển số TT79 & Thuế LPTB — ${deal.code}`,
      subtitle: `KH: ${deal.buyerName || deal.leadName} · Xe: ${deal.modelName} · VIN: ${deal.vin || '—'} · Biển: ${deal.licensePlate || 'Chờ bấm biển'}`,
      columns: ['Hạng mục', 'Giá trị'],
      rows: [
        ['Mã Thương vụ', deal.code],
        ['Khách hàng', `${deal.buyerName || deal.leadName} (${deal.buyerPhone || '—'})`],
        ['Mẫu xe / Màu', `${deal.modelName} (${deal.color || '—'})`],
        ['Số VIN / Số máy / Số khung', `${deal.vin || '—'} / ${deal.engineNo || '—'} / ${deal.chassisNo || '—'}`],
        ['Giá xe sau chiết khấu', fmtMoney(deal.finalPrice)],
        ['Giá tính LPTB', fmtMoney(deal.taxBasePrice)],
        ['Thuế GTGT (VAT)', fmtMoney(deal.vatAmount)],
        ['Lệ phí trước bạ (LPTB)', fmtMoney(deal.registrationFee)],
        ['Phí cấp biển số TT79', fmtMoney(deal.plateFee)],
        ['Bảo hiểm & Đăng kiểm', fmtMoney(deal.insuranceAmount)],
        ['Phụ kiện 3S', fmtMoney(deal.accessoriesAmount)],
        ['Tổng giá lăn bánh', fmtMoney(deal.totalPayable)],
        ['Còn phải thu', fmtMoney(deal.remaining)],
        ['Số HĐĐT TT78', deal.einvoiceNo || handover?.einvoiceNo || 'Chưa xuất'],
        ['Biển số TT79', deal.licensePlate || 'Chờ bấm biển']
      ]
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BienSo-${deal.code}-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BienSo-${deal.code}-${today}.pdf` })
    }
  }, [deal, handover])

  const handleSavePlate = async (e) => {
    e.preventDefault()
    if (!deal) return
    setSaving(true)
    try {
      const res = await api.registerDealPlate(deal.id, {
        licensePlate: plateForm.licensePlate,
        einvoiceNo: plateForm.einvoiceNo,
        actor: plateForm.actor || 'Kế toán Showroom'
      })
      flash(true, res.data.msg)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleSaveVin = async (e) => {
    e.preventDefault()
    if (!deal) return
    setSaving(true)
    try {
      const res = await api.assignVehicle(deal.id, {
        vin: vinForm.vin,
        engineNo: vinForm.engineNo,
        chassisNo: vinForm.chassisNo,
        color: vinForm.color,
        licensePlate: deal.licensePlate
      })
      flash(true, res.data.msg || 'Đã cập nhật định danh VIN / Số máy / Số khung.')
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleCollectRemaining = async () => {
    if (!deal || deal.remaining <= 0) return
    setSaving(true)
    try {
      const rec = await api.createPayment(deal.id, {
        receiptType: 'Counterpart',
        paymentMethod: 'VietQR',
        amount: deal.remaining,
        bankRefNo: `TT-${deal.code}`,
        note: 'Thu đủ công nợ còn lại để hoàn tất thủ tục LPTB & bấm biển số TT79'
      })
      await api.verifyPayment(rec.data.id, 'Kế toán Showroom')
      flash(true, `Đã lập phiếu thu & đối soát đủ ${fmtMoney(deal.remaining)} cho ${deal.code}`)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const handleDealStatusAction = async (toStatus, label) => {
    if (!deal) return
    setSaving(true)
    try {
      const res = await api.dealAction(deal.id, toStatus, '', toStatus === 2)
      flash(true, res.data?.msg || `Đã chuyển trạng thái → ${label}`)
      await loadAll()
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  if (loading && !deal) return <p className="muted">Đang tải hồ sơ đăng ký biển số &amp; thuế trước bạ…</p>
  if (err && !deal) {
    return (
      <div data-no-row-detail="true">
        <div className="toolbar">
          <Link to="/plate-registration" className="btn gray sm">← Danh sách Đăng ký Biển số</Link>
        </div>
        <Flash msg={{ ok: false, text: err }} />
      </div>
    )
  }
  if (!deal) return null

  const einvoiceDisplay = deal.einvoiceNo || handover?.einvoiceNo || ''
  const timelineSteps = [
    { key: 'vin', title: '1. Định danh VIN & Khung/Máy', done: Boolean(deal.vin), detail: deal.vin || 'Chưa gán VIN' },
    { key: 'payment', title: '2. Tất toán Công nợ', done: deal.remaining <= 0, detail: deal.remaining <= 0 ? 'Đã thu đủ' : `Còn ${fmtMoney(deal.remaining)}` },
    { key: 'tax', title: '3. HĐĐT TT78 & Nộp LPTB', done: Boolean(einvoiceDisplay) || regSteps.taxPaid, detail: einvoiceDisplay || 'Chờ phát hành HĐĐT' },
    { key: 'inspect', title: '4. Đăng kiểm & Bấm Biển TT79', done: Boolean(deal.licensePlate), detail: deal.licensePlate || 'Chờ cấp biển' },
    { key: 'cavet', title: '5. Cavet gốc & Lễ Giao xe', done: deal.status === 2 || regSteps.cavetReceived, detail: deal.status === 2 ? 'Đã bàn giao' : (handover?.isReady ? 'Sẵn sàng giao xe' : 'Đang hoàn thiện') }
  ]
  const firstPendingIdx = timelineSteps.findIndex(s => !s.done)

  return (
    <div data-no-row-detail="true">
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/plate-registration" className="btn gray sm">← Danh sách Biển số TT79</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/plate-registration">Thanh toán &amp; Đăng ký biển số</Link> / <strong>{deal.code}</strong>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>{deal.code} — {deal.buyerName || deal.leadName} ({deal.modelName})</h1>
                <Badge text={deal.statusText} css={deal.statusCss} />
                <Badge text={deal.licensePlate || 'Chờ bấm biển'} css={deal.licensePlate ? 'success' : 'warning'} />
              </div>
            </div>
          </div>
          <div className="actions">
            {allDeals.length > 1 && (
              <select
                style={{ maxWidth: 225 }}
                aria-label="Chuyển hồ sơ đăng ký biển số"
                value={deal.id}
                onChange={e => navigate(`/plate-registration/${e.target.value}`)}
              >
                {allDeals.map(x => (
                  <option key={x.id} value={x.id}>{x.code} — {x.buyerName || x.leadName}</option>
                ))}
              </select>
            )}
            <Link className="btn ghost sm" to={`/deals/${deal.id}`}>Hồ sơ Deal →</Link>
            <Link className="btn ghost sm" to={`/handover/${deal.id}`}>PDI &amp; Giao xe →</Link>
            <button type="button" className="btn teal sm" onClick={() => api.exportDealProposalPdf(deal.id, deal.code).catch(e => flash(false, e.message))}>
              In Phiếu Deal (.pdf)
            </button>
          </div>
        </div>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}
      {msg && <Flash msg={msg} />}

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19 }}>{fmtMoney(deal.totalPayable)}</div>
          <div className="l">Tổng lăn bánh (Giá xe sau CK {fmtMoney(deal.finalPrice)})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: deal.remaining > 0 ? 'var(--danger)' : 'var(--success)' }}>
            {fmtMoney(deal.remaining)}
          </div>
          <div className="l">Còn phải thu (Đã cọc {fmtMoney(deal.depositAmount)})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 19, color: 'var(--info)' }}>{fmtMoney(totalTaxAndPlate)}</div>
          <div className="l">LPTB + Phí biển ({deal.provinceCode || 'HN'} · {matchedRule?.feeZone || 'Khu vực I'})</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 17, color: deal.licensePlate ? 'var(--success)' : 'var(--warning)' }}>
            {deal.licensePlate || 'Chờ bấm biển'}
          </div>
          <div className="l">HĐĐT TT78: {einvoiceDisplay || 'Chưa phát hành'}</div>
        </div>
      </div>

      {/* Step-by-step Registration Timeline */}
      <div className="card">
        <h3 style={{ marginTop: 0 }}>Lộ trình Đăng kiểm · Nộp LPTB · Bấm Biển TT79 · Cấp Cavet</h3>
        <div className="stage-stepper">
          {timelineSteps.map((st, idx) => {
            const cls = st.done ? 'done' : idx === firstPendingIdx ? 'active' : ''
            return (
              <div key={st.key} className={`stage-step ${cls}`}>
                {st.title} <span style={{ opacity: 0.85, fontWeight: 500 }}>· {st.detail}</span>
              </div>
            )
          })}
        </div>
      </div>

      {/* 3 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'fees'} className={`fp-tab ${tab === 'fees' ? 'active' : ''}`} onClick={() => setTab('fees')}>
          1. Định danh VIN &amp; Bảng kê Thuế / LPTB
        </button>
        <button type="button" role="tab" aria-selected={tab === 'workflow'} className={`fp-tab ${tab === 'workflow' ? 'active' : ''}`} onClick={() => setTab('workflow')}>
          2. Bấm Biển TT79, Cavet &amp; Chuyển trạng thái
        </button>
        <button type="button" role="tab" aria-selected={tab === 'docs'} className={`fp-tab ${tab === 'docs' ? 'active' : ''}`} onClick={() => setTab('docs')}>
          3. Phiếu thu ({payments.length}), XML TT78 &amp; Nhật ký
        </button>
      </div>

      {/* TAB 1: VIN SPECS & TAX/FEE BREAKDOWN */}
      {tab === 'fees' && (
        <div className="grid-2">
          <div className="card">
            <h2>Thông số Định danh Xe &amp; Chủ sở hữu</h2>
            <dl className="dl" style={{ marginBottom: 14 }}>
              <dt>Chủ xe đăng ký</dt><dd><strong>{deal.buyerName || deal.leadName}</strong></dd>
              <dt>SĐT / CCCD</dt><dd>{deal.buyerPhone || '—'} · {deal.buyerIdNo || '—'}</dd>
              <dt>Địa chỉ đăng ký</dt><dd>{deal.buyerAddress || '—'} ({deal.provinceCode || 'HN'})</dd>
              <dt>Mẫu xe / Màu</dt><dd><strong>{deal.modelName}</strong> · {deal.color || '—'}</dd>
              <dt>Số khung (VIN)</dt><dd><strong>{deal.vin || 'Chưa gán VIN'}</strong></dd>
              <dt>Số máy (Engine No)</dt><dd>{deal.engineNo || '—'}</dd>
              <dt>Số khung gầm (Chassis)</dt><dd>{deal.chassisNo || '—'}</dd>
              <dt>Biển số TT79</dt><dd>{deal.licensePlate ? <Badge text={deal.licensePlate} css="success" /> : <Badge text="Chờ bấm biển" css="warning" />}</dd>
              <dt>TVBH phụ trách</dt><dd>{deal.salesPerson || '—'}</dd>
            </dl>

            {deal.status !== 2 && (
              <form className="fp-box" style={{ marginBottom: 0 }} onSubmit={handleSaveVin}>
                <h3 style={{ marginTop: 0 }}>Cập nhật Định danh Xe (VIN / Số máy / Số khung)</h3>
                <div className="row">
                  <Field label="Số VIN">
                    <input value={vinForm.vin} onChange={e => setVinForm({ ...vinForm, vin: e.target.value })} placeholder="VD: RLHUC2850TY000123" />
                  </Field>
                  <Field label="Màu sơn">
                    <input value={vinForm.color} onChange={e => setVinForm({ ...vinForm, color: e.target.value })} />
                  </Field>
                </div>
                <div className="row">
                  <Field label="Số máy (EngineNo)">
                    <input value={vinForm.engineNo} onChange={e => setVinForm({ ...vinForm, engineNo: e.target.value })} />
                  </Field>
                  <Field label="Số khung (ChassisNo)">
                    <input value={vinForm.chassisNo} onChange={e => setVinForm({ ...vinForm, chassisNo: e.target.value })} />
                  </Field>
                </div>
                <div className="actions" style={{ marginTop: 10 }}>
                  <button type="submit" className="btn ghost xs" disabled={saving}>Lưu Định danh Xe</button>
                </div>
              </form>
            )}
          </div>

          <div className="card">
            <h2>Bảng kê Thuế Trước bạ &amp; Chi phí Lăn bánh</h2>
            {matchedRule && (
              <div className="fp-box" style={{ marginBottom: 12 }}>
                <strong>Biểu thuế áp dụng ({matchedRule.provinceName} — {matchedRule.feeZone}):</strong>
                <div className="muted" style={{ fontSize: 12, marginTop: 3 }}>
                  LPTB Xe con: {matchedRule.passengerLptbPct}% · Bán tải: {matchedRule.pickupLptbPct}% · Xe điện BEV: {matchedRule.evLptbPct}% · Phí biển: {fmtMoney(matchedRule.plateFeeVnd)}
                  {matchedRule.legalNote ? ` · ${matchedRule.legalNote}` : ''}
                </div>
              </div>
            )}
            <div className="table-wrap" style={{ marginBottom: 0 }}>
              <table>
                <thead>
                  <tr>
                    <th>Khoản mục thuế &amp; phí</th>
                    <th className="right">Số tiền (VNĐ)</th>
                  </tr>
                </thead>
                <tbody>
                  <tr><td>Giá niêm yết xe</td><td className="right">{fmtMoney(deal.price)}</td></tr>
                  <tr><td>Chiết khấu / Khuyến mãi</td><td className="right" style={{ color: 'var(--danger)' }}>− {fmtMoney(deal.discount)}</td></tr>
                  <tr><td><strong>Giá xuất hóa đơn ({deal.isPriceVatInclusive ? 'đã gồm VAT' : 'chưa VAT'})</strong></td><td className="right"><strong>{fmtMoney(deal.finalPrice)}</strong></td></tr>
                  <tr><td>Giá tính lệ phí trước bạ (Bộ Tài chính)</td><td className="right">{fmtMoney(deal.taxBasePrice)}</td></tr>
                  <tr><td>Thuế GTGT (VAT tách trên HĐĐT)</td><td className="right">{fmtMoney(deal.vatAmount)}</td></tr>
                  <tr><td><strong>Lệ phí trước bạ (LPTB)</strong></td><td className="right"><strong>{fmtMoney(deal.registrationFee)}</strong></td></tr>
                  <tr><td><strong>Phí cấp biển số định danh (TT79)</strong></td><td className="right"><strong>{fmtMoney(deal.plateFee)}</strong></td></tr>
                  <tr><td>Bảo hiểm, Đăng kiểm &amp; Đường bộ</td><td className="right">{fmtMoney(deal.insuranceAmount)}</td></tr>
                  <tr><td>Gói Phụ kiện 3S</td><td className="right">{fmtMoney(deal.accessoriesAmount)}</td></tr>
                  <tr style={{ background: '#f0fdf4' }}>
                    <td><strong>TỔNG CHI PHÍ LĂN BÁNH</strong></td>
                    <td className="right"><strong style={{ color: 'var(--brand)', fontSize: 14.5 }}>{fmtMoney(deal.totalPayable)}</strong></td>
                  </tr>
                  <tr><td>Đã đặt cọc / thanh toán</td><td className="right">{fmtMoney(deal.depositAmount)}</td></tr>
                  {deal.loanAmount > 0 && (
                    <tr><td>Khoản vay Ngân hàng ({deal.bankName || 'NH'})</td><td className="right">{fmtMoney(deal.loanAmount)}</td></tr>
                  )}
                  <tr>
                    <td><strong>CÒN PHẢI THU</strong></td>
                    <td className="right"><strong style={{ color: deal.remaining > 0 ? 'var(--danger)' : 'var(--success)' }}>{fmtMoney(deal.remaining)}</strong></td>
                  </tr>
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}

      {/* TAB 2: REGISTRATION WORKFLOW & STATUS TRANSITIONS */}
      {tab === 'workflow' && (
        <div className="grid-2">
          <div className="card">
            <h2>Cập nhật Biển số TT79 &amp; Hóa đơn Điện tử TT78</h2>
            <form className="fp-box" onSubmit={handleSavePlate}>
              <Field label="Biển số đăng ký TT79 *">
                <input required value={plateForm.licensePlate} onChange={e => setPlateForm({ ...plateForm, licensePlate: e.target.value })} placeholder="VD: 30K-889.99" />
              </Field>
              <Field label="Số Hóa đơn Điện tử TT78">
                <input value={plateForm.einvoiceNo} onChange={e => setPlateForm({ ...plateForm, einvoiceNo: e.target.value })} placeholder={`HD-${deal.code}`} />
              </Field>
              <Field label="Kế toán / Nhân sự thực hiện">
                <input value={plateForm.actor} onChange={e => setPlateForm({ ...plateForm, actor: e.target.value })} />
              </Field>
              <div className="actions" style={{ justifyContent: 'flex-start', marginTop: 12 }}>
                <button type="submit" className="btn sm" disabled={saving}>
                  {deal.licensePlate ? 'Cập nhật Biển số & HĐĐT' : 'Lưu Biển số & Phát hành HĐĐT'}
                </button>
                {deal.remaining > 0 && (
                  <button type="button" className="btn warn sm" disabled={saving} onClick={handleCollectRemaining}>
                    Thu đủ &amp; Đối soát {fmtMoney(deal.remaining)}
                  </button>
                )}
              </div>
            </form>

            <div className="section-t">Checklist Hồ sơ Đăng kiểm · Biển số · Cavet</div>
            <div className="check-grid">
              <label className={`check-item ${regSteps.taxPaid ? 'checked' : ''}`} style={{ margin: 0, cursor: 'pointer' }}>
                <input type="checkbox" checked={regSteps.taxPaid} onChange={e => setRegSteps(s => ({ ...s, taxPaid: e.target.checked }))} />
                <div><strong>Nộp LPTB &amp; Giấy nộp tiền NSNN</strong><div className="muted" style={{ fontSize: 11.5 }}>{fmtMoney(deal.registrationFee)}</div></div>
              </label>
              <label className={`check-item ${regSteps.inspected ? 'checked' : ''}`} style={{ margin: 0, cursor: 'pointer' }}>
                <input type="checkbox" checked={regSteps.inspected} onChange={e => setRegSteps(s => ({ ...s, inspected: e.target.checked }))} />
                <div><strong>Đăng kiểm &amp; Tem kiểm định</strong><div className="muted" style={{ fontSize: 11.5 }}>PDI {handover?.pdiPassedCount ?? 0}/{handover?.pdiTotalCount ?? 12}</div></div>
              </label>
              <label className={`check-item ${Boolean(deal.licensePlate) ? 'checked' : ''}`} style={{ margin: 0 }}>
                <input type="checkbox" checked={Boolean(deal.licensePlate)} readOnly />
                <div><strong>Bấm biển định danh TT79</strong><div className="muted" style={{ fontSize: 11.5 }}>{deal.licensePlate || 'Chờ cập nhật'}</div></div>
              </label>
              <label className={`check-item ${regSteps.cavetReceived ? 'checked' : ''}`} style={{ margin: 0, cursor: 'pointer' }}>
                <input type="checkbox" checked={regSteps.cavetReceived} onChange={e => setRegSteps(s => ({ ...s, cavetReceived: e.target.checked }))} />
                <div><strong>Giấy hẹn / Cavet gốc</strong><div className="muted" style={{ fontSize: 11.5 }}>{regSteps.cavetReceived ? 'Đã nhận bàn giao' : 'Đang chờ CSGT trả'}</div></div>
              </label>
            </div>
          </div>

          <div className="card">
            <h2>Chuyển trạng thái Thương vụ &amp; Cổng Giao xe</h2>
            <div className="fp-box">
              <div style={{ marginBottom: 8 }}>
                Trạng thái hiện tại: <Badge text={deal.statusText} css={deal.statusCss} /> · Phễu: <strong>{deal.funnelText}</strong>
              </div>
              {handover && !handover.isReady && handover.blockingReasons?.length > 0 && (
                <div className="flash err" style={{ marginBottom: 10 }}>
                  <strong>Điều kiện còn thiếu trước khi giao xe:</strong> {handover.blockingReasons.join(' · ')}
                </div>
              )}
              <div className="actions" style={{ justifyContent: 'flex-start' }}>
                {deal.status === 0 && (
                  <button type="button" className="btn ghost sm" disabled={saving} onClick={() => handleDealStatusAction(1, 'Đã cọc')}>
                    Chuyển sang Đã đặt cọc
                  </button>
                )}
                {deal.status === 1 && (
                  <button type="button" className="btn sm" disabled={saving} onClick={() => handleDealStatusAction(2, 'Đã giao xe')}>
                    Xác nhận Đã giao xe (Kiểm tra PDI Guard)
                  </button>
                )}
                <Link className="btn teal sm" to={`/handover/${deal.id}`}>
                  Mở Trang PDI &amp; Lễ Giao xe →
                </Link>
              </div>
            </div>

            <div className="section-t">Chứng từ Liên thông</div>
            <dl className="dl">
              <dt>HĐĐT TT78</dt><dd>{einvoiceDisplay || 'Chưa phát hành'}</dd>
              <dt>Bảo hiểm MiniInsurance</dt><dd>{deal.insurancePolicyCode || 'Chưa kích hoạt'}</dd>
              <dt>Tem bảo hành MiniStamp</dt><dd>{deal.warrantyStampCode || 'Chưa kích hoạt'}</dd>
              <dt>Điểm thưởng Loyalty</dt><dd>{deal.loyaltyInfo || 'Chưa cộng điểm'}</dd>
            </dl>
          </div>
        </div>
      )}

      {/* TAB 3: PAYMENTS, XML & AUDIT */}
      {tab === 'docs' && (
        <div className="grid-2">
          <div className="card">
            <h2>Lịch sử Phiếu thu của {deal.code} ({payments.length})</h2>
            <div className="table-wrap" style={{ marginBottom: 12 }}>
              <table>
                <thead>
                  <tr>
                    <th>Số phiếu</th>
                    <th>Loại</th>
                    <th>Phương thức</th>
                    <th className="right">Số tiền</th>
                    <th>Đối soát</th>
                  </tr>
                </thead>
                <tbody>
                  {payments.map(p => (
                    <tr key={p.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/payments/${p.id}`)}>
                      <td><Link to={`/payments/${p.id}`} onClick={e => e.stopPropagation()}><strong>{p.receiptNo}</strong></Link></td>
                      <td><Badge text={p.receiptType} css={p.receiptType === 'Refund' ? 'danger' : 'primary'} /></td>
                      <td>{p.paymentMethod}</td>
                      <td className="right"><strong>{fmtMoney(p.amount)}</strong></td>
                      <td><Badge text={p.verificationStatus} css={p.verificationStatus === 'Verified' ? 'success' : 'warning'} /></td>
                    </tr>
                  ))}
                  {payments.length === 0 && (
                    <tr><td colSpan={5} className="muted">Chưa có phiếu thu nào.</td></tr>
                  )}
                </tbody>
              </table>
            </div>

            <h3>Preview XML Hóa đơn TT78</h3>
            <pre className="xml-box">
              {handover?.einvoiceXmlPreview || 'Chưa sinh XML TT78 — nhập Số HĐĐT TT78 và lưu hoặc mở màn hình PDI để phát hành.'}
            </pre>
          </div>

          <div className="card">
            <h2>Nhật ký Kiểm toán Hồ sơ ({audits.length})</h2>
            <div className="table-wrap" style={{ marginBottom: 0 }}>
              <table>
                <thead>
                  <tr>
                    <th>Thời gian</th>
                    <th>Hành động</th>
                    <th>Người thực hiện</th>
                    <th>Chi tiết</th>
                  </tr>
                </thead>
                <tbody>
                  {audits.map(a => (
                    <tr key={a.id}>
                      <td style={{ whiteSpace: 'nowrap' }}>{fmtDateTime(a.createdAt)}</td>
                      <td><span className="pill">{a.action}</span></td>
                      <td>{a.actor}</td>
                      <td>{a.detail}</td>
                    </tr>
                  ))}
                  {audits.length === 0 && (
                    <tr><td colSpan={4} className="muted">Chưa có nhật ký kiểm toán.</td></tr>
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
