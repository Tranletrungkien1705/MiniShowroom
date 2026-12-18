import React, { useCallback, useEffect, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, fmtMoney, PAYMETHODS } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import CrossAppDiagram from '../components/CrossAppDiagram'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const LOAN_CSS = {
  CollectingDocs: 'secondary', Submitted: 'info', Appraised: 'primary',
  GuaranteeIssued: 'warning', MortgageRegistered: 'info', Disbursed: 'success', Rejected: 'danger'
}

export default function DealDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const isNew = !id || id === 'new'
  const navigate = useNavigate()

  const [tab, setTab] = useState('info')
  const [loading, setLoading] = useState(!isNew)
  const [saving, setSaving] = useState(false)
  const [err, setErr] = useState('')
  const [msg, setMsg] = useState(null)

  const [d, setD] = useState(null)
  const [hc, setHc] = useState(null)
  const [payments, setPayments] = useState([])
  const [loans, setLoans] = useState([])
  const [leads, setLeads] = useState([])
  const [models, setModels] = useState([])
  const [provinces, setProvinces] = useState([])
  const [accessories, setAccessories] = useState([])
  const [promotions, setPromotions] = useState([])
  const [availableUnits, setAvailableUnits] = useState([])

  // Create / Edit Deal form
  const [dealForm, setDealForm] = useState({
    leadId: '',
    modelId: '',
    provinceCode: 'HN',
    price: '',
    discount: 0,
    depositAmount: 0,
    accessoriesAmount: 10000000,
    paymentMethod: 0,
    bankName: 'Techcombank',
    loanAmount: 0,
    loanTermMonths: 60,
    annualInterestRate: 7.9,
    expectedDelivery: '',
    color: '',
    salesPerson: ''
  })

  // Cancel inline state
  const [cancelReason, setCancelReason] = useState('')
  const [showCancel, setShowCancel] = useState(false)

  // Tab 3: Payment & Loan inline forms
  const [payForm, setPayForm] = useState({
    receiptType: 'Deposit',
    paymentMethod: 'VietQR',
    amount: 50000000,
    bankRefNo: '',
    note: ''
  })
  const [loanForm, setLoanForm] = useState({
    bankCode: 'TCB',
    loanAmount: 600000000,
    termMonths: 60,
    interestRatePct: 7.9,
    note: ''
  })
  const [loanAct, setLoanAct] = useState(null)

  // Tab 4: Assign VIN + Swap VIN + Plate Registration inline forms
  const [assignForm, setAssignForm] = useState({
    vin: '', engineNo: '', chassisNo: '', color: '', licensePlate: ''
  })
  const [swapForm, setSwapForm] = useState({ newVin: '', reason: '' })
  const [plateForm, setPlateForm] = useState({ licensePlate: '', einvoiceNo: '' })

  const flash = (ok, text) => { setMsg({ ok, text }); notify(ok, text) }

  const loadMasters = useCallback(async () => {
    const [mRes, pRes, aRes, prRes, lRes] = await Promise.all([
      api.models(false).catch(() => ({ data: [] })),
      api.calculatorPresets().catch(() => ({ data: { provinces: [] } })),
      api.mastersList('accessories', { page: 1, pageSize: 30 }).catch(() => ({ data: { items: [] } })),
      api.mastersList('promotions', { page: 1, pageSize: 30 }).catch(() => ({ data: { items: [] } })),
      api.leads(null, '', null).catch(() => ({ data: [] }))
    ])
    const mList = mRes.data || []
    const lList = Array.isArray(lRes.data) ? lRes.data : (lRes.data?.items || [])
    setModels(mList)
    setProvinces(pRes.data?.provinces || [])
    setAccessories(aRes.data?.items || [])
    setPromotions(prRes.data?.items || [])
    setLeads(lList)
    if (isNew) {
      setDealForm(f => ({
        ...f,
        leadId: f.leadId || lList[0]?.id || '',
        modelId: f.modelId || mList[0]?.id || ''
      }))
    }
  }, [isNew])

  const loadDeal = useCallback(async () => {
    if (isNew || !id) return
    setLoading(true); setErr('')
    try {
      const r = await api.deal(id)
      const deal = r.data
      setD(deal)
      setDealForm({
        leadId: deal.leadId,
        modelId: deal.modelId,
        provinceCode: deal.provinceCode || 'HN',
        price: deal.price ?? '',
        discount: deal.discount ?? 0,
        depositAmount: deal.depositAmount ?? 0,
        accessoriesAmount: deal.accessoriesAmount ?? 0,
        paymentMethod: deal.paymentMethod ?? 0,
        bankName: deal.bankName || 'Techcombank',
        loanAmount: deal.loanAmount ?? 0,
        loanTermMonths: deal.loanTermMonths ?? 60,
        annualInterestRate: deal.annualInterestRate ?? 7.9,
        expectedDelivery: deal.expectedDelivery ? deal.expectedDelivery.slice(0, 10) : '',
        color: deal.color || '',
        salesPerson: deal.salesPerson || ''
      })
      setAssignForm({
        vin: deal.vin || '',
        engineNo: deal.engineNo || '',
        chassisNo: deal.chassisNo || '',
        color: deal.color || '',
        licensePlate: deal.licensePlate || ''
      })
      setPlateForm({
        licensePlate: deal.licensePlate || '',
        einvoiceNo: deal.einvoiceNo || `HD-${deal.code}`
      })
      setPayForm(p => ({
        ...p,
        amount: deal.remaining > 0 ? Math.min(50000000, deal.remaining) : 0,
        bankRefNo: p.bankRefNo || `COC-${deal.code}`
      }))
      setLoanForm(lf => ({
        ...lf,
        loanAmount: deal.loanAmount > 0 ? deal.loanAmount : Math.round((deal.totalPayable || 700000000) * 0.7)
      }))

      const [hcRes, payRes, loanRes, availRes] = await Promise.all([
        api.getHandover(id).catch(() => ({ data: null })),
        api.dealPayments(id).catch(() => ({ data: [] })),
        api.loans({ q: deal.code, page: 1, pageSize: 20 }).catch(() => ({ data: { items: [] } })),
        api.availableVehicles(deal.modelId).catch(() => ({ data: [] }))
      ])
      setHc(hcRes.data)
      setPayments(Array.isArray(payRes.data) ? payRes.data : [])
      setLoans((loanRes.data?.items || []).filter(x => x.dealCode === deal.code || x.dealId === deal.id))
      setAvailableUnits(availRes.data || [])
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoading(false)
    }
  }, [id, isNew])

  useEffect(() => {
    loadMasters()
    if (!isNew) loadDeal()
  }, [isNew, loadDeal, loadMasters, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (!d) return { title: 'Tạo Thương vụ & Hợp đồng Bán xe' }
    const payload = {
      title: `Hồ sơ Thương vụ ${d.code} — ${d.buyerName || d.leadName}`,
      subtitle: `Xe: ${d.modelName} · VIN: ${d.vin || 'Chưa gán'} · Tổng lăn bánh: ${fmtMoney(d.totalPayable)}`,
      columns: ['Hạng mục', 'Giá trị'],
      rows: [
        ['Mã Deal', d.code],
        ['Khách hàng', `${d.buyerName || d.leadName} (${d.buyerPhone || ''})`],
        ['Mẫu xe / Màu', `${d.modelName} ${d.color || ''}`],
        ['Giá sau CK (gồm VAT)', fmtMoney(d.finalPrice)],
        ['Thuế trước bạ + Biển + BH', fmtMoney((d.registrationFee || 0) + (d.plateFee || 0) + (d.insuranceAmount || 0))],
        ['Phụ kiện 3S', fmtMoney(d.accessoriesAmount)],
        ['Tổng lăn bánh', fmtMoney(d.totalPayable)],
        ['Đã đặt cọc', fmtMoney(d.depositAmount)],
        ['Còn phải thu', fmtMoney(d.remaining)],
        ['VIN / Biển số', `${d.vin || '—'} / ${d.licensePlate || '—'}`]
      ]
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-Deal-${d.code}-${today}.xlsx` }),
      onExportPdf: () => api.exportDealProposalPdf(d.id, d.code)
    }
  }, [d])

  // Rolling price preview calculations
  const selModel = models.find(x => x.id === Number(dealForm.modelId))
  const selProv = provinces.find(p => p.code === dealForm.provinceCode) || { registrationRate: 0.12, plateFee: 20000000, name: 'Hà Nội' }
  const calcPrice = dealForm.price !== '' ? Number(dealForm.price) : (selModel?.listPrice || 0)
  const calcDiscount = Math.min(Math.max(0, Number(dealForm.discount || 0)), calcPrice)
  const calcFinal = Math.max(0, calcPrice - calcDiscount)
  const calcVat = Math.round(calcFinal * 0.10 / 1.10)
  const isEv = (selModel?.fuelType || '').toLowerCase().includes('điện') || (selModel?.fuelType || '').toLowerCase().includes('bev')
  const calcRegRate = isEv ? 0 : (selProv.registrationRate ?? 0.10)
  const calcRegFee = Math.round(calcPrice * calcRegRate)
  const calcPlateFee = selProv.plateFee ?? 20000000
  const calcInsFee = Math.round(calcPrice * 0.014) + 340000 + 1560000 + ((selModel?.seats || 5) >= 6 ? 873400 : 480700)
  const calcAcc = Math.max(0, Number(dealForm.accessoriesAmount || 0))
  const calcTotal = calcFinal + calcRegFee + calcPlateFee + calcInsFee + calcAcc

  const saveDealForm = async (e) => {
    e.preventDefault()
    setSaving(true)
    try {
      const payload = {
        leadId: Number(dealForm.leadId),
        modelId: Number(dealForm.modelId),
        provinceCode: dealForm.provinceCode,
        price: calcPrice,
        discount: calcDiscount,
        depositAmount: Number(dealForm.depositAmount || 0),
        isPriceVatInclusive: true,
        vatAmount: calcVat,
        registrationFee: calcRegFee,
        plateFee: calcPlateFee,
        insuranceAmount: calcInsFee,
        accessoriesAmount: calcAcc,
        paymentMethod: Number(dealForm.paymentMethod),
        bankName: Number(dealForm.paymentMethod) === 2 ? dealForm.bankName : null,
        loanAmount: Number(dealForm.paymentMethod) === 2 ? Number(dealForm.loanAmount || 0) : 0,
        loanTermMonths: Number(dealForm.loanTermMonths || 60),
        annualInterestRate: Number(dealForm.annualInterestRate || 7.9),
        expectedDelivery: dealForm.expectedDelivery || null,
        color: dealForm.color || selModel?.color || null,
        salesPerson: dealForm.salesPerson || null
      }
      if (isNew) {
        const res = await api.createDeal(payload)
        const newId = res.data?.id || res.data?.dealId
        notify(true, 'Đã tạo Thương vụ & Hợp đồng mới (chuẩn VN 2026).')
        navigate(newId ? `/deals/${newId}` : '/deals')
      } else {
        await api.updateDeal(id, payload)
        flash(true, 'Đã cập nhật thông tin & chi phí lăn bánh thương vụ.')
        loadDeal()
      }
    } catch (ex) {
      flash(false, ex.message)
    } finally {
      setSaving(false)
    }
  }

  const doDealAction = async (to, reason = '') => {
    try {
      const res = await api.dealAction(id, to, reason, false)
      flash(true, res.data.msg || 'Đã cập nhật trạng thái thương vụ.')
      setShowCancel(false); setCancelReason('')
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const doAddAccessoryPackage = async (pkg) => {
    if (!d) return
    const nextAcc = Number(dealForm.accessoriesAmount || 0) + Number(pkg.retailPrice || 0)
    setDealForm(f => ({ ...f, accessoriesAmount: nextAcc }))
    if (hc) {
      const nextNote = [hc.accessoriesNote, `${pkg.packageName} (${fmtMoney(pkg.retailPrice)})`].filter(Boolean).join(' · ')
      try {
        const res = await api.saveHandover(d.id, { ...hc, accessoriesNote: nextNote })
        setHc(res.data?.handover || { ...hc, accessoriesNote: nextNote })
        flash(true, `Đã bổ sung gói "${pkg.packageName}" vào danh sách phụ kiện (nhấn Lưu cập nhật ở Tab 1 để chốt tổng tiền mới).`)
      } catch (ex) { flash(false, ex.message) }
    } else {
      flash(true, `Đã cộng gói "${pkg.packageName}" vào tổng phụ kiện (nhấn Lưu cập nhật ở Tab 1 để chốt tổng tiền mới).`)
    }
  }

  const handleCreatePayment = async (e) => {
    e.preventDefault()
    try {
      const res = await api.createPayment(d.id, {
        receiptType: payForm.receiptType,
        paymentMethod: payForm.paymentMethod,
        amount: Number(payForm.amount) || 0,
        bankRefNo: payForm.bankRefNo,
        note: payForm.note
      })
      flash(true, `Đã lập phiếu thu ${res.data.receiptNo}`)
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const handleVerifyPayment = async (p) => {
    try {
      await api.verifyPayment(p.id, 'Kế toán trưởng')
      flash(true, `Đã đối soát tiền về cho ${p.receiptNo}`)
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const handleCreateLoan = async (e) => {
    e.preventDefault()
    try {
      const res = await api.createLoan({
        dealId: d.id,
        bankCode: loanForm.bankCode,
        loanAmount: Number(loanForm.loanAmount) || 0,
        termMonths: Number(loanForm.termMonths) || 60,
        interestRatePct: Number(loanForm.interestRatePct) || 7.9,
        note: loanForm.note
      })
      flash(true, `Đã nộp hồ sơ vay ${res.data.loanNo}`)
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const handleTransitionLoan = async (e) => {
    e.preventDefault()
    if (!loanAct) return
    try {
      await api.transitionLoan(loanAct.id, loanAct)
      flash(true, `Đã cập nhật hồ sơ vay ${loanAct.loanNo} → ${loanAct.status}`)
      setLoanAct(null)
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const handleAssignVin = async (e) => {
    e.preventDefault()
    try {
      await api.assignVehicle(d.id, assignForm)
      flash(true, 'Đã lưu định danh xe (VIN / Số máy / Số khung).')
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const handleSwapVin = async (e) => {
    e.preventDefault()
    try {
      const r = await api.swapDealVin(d.id, swapForm.newVin, swapForm.reason)
      flash(true, r.data.msg)
      setSwapForm({ newVin: '', reason: '' })
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const handleSavePlate = async (e) => {
    e.preventDefault()
    try {
      const r = await api.registerDealPlate(d.id, {
        licensePlate: plateForm.licensePlate,
        einvoiceNo: plateForm.einvoiceNo,
        actor: 'Kế toán Showroom'
      })
      flash(true, r.data.msg)
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  const completeDeliveryGuard = async () => {
    try {
      const res = await api.completeHandover(d.id)
      flash(true, res.data.msg)
      loadDeal()
    } catch (ex) { flash(false, ex.message) }
  }

  // CREATE MODE (/deals/new)
  if (isNew) {
    return (
      <div className="card">
        <div className="fp-head">
          <div className="fp-head-left">
            <Link to="/deals" className="btn gray sm">← Quay lại</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/deals">Đơn hàng &amp; Hợp đồng</Link> / Tạo mới
              </div>
              <h1 style={{ margin: 0 }}>Tạo Thương vụ / Hợp đồng Bán xe mới (Chuẩn VN 2026)</h1>
            </div>
          </div>
        </div>

        <Flash msg={msg} />
        <form onSubmit={saveDealForm}>
          <div className="grid-2">
            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3>1. Thông tin Khách hàng &amp; Cấu hình Xe</h3>
              <Field label="Khách hàng (Lead) *">
                <select required value={dealForm.leadId} onChange={e => setDealForm({ ...dealForm, leadId: e.target.value })}>
                  <option value="">-- Chọn khách hàng --</option>
                  {leads.map(l => <option key={l.id} value={l.id}>{l.code} — {l.name} ({l.phone})</option>)}
                </select>
              </Field>
              <Field label="Mẫu xe *">
                <select required value={dealForm.modelId} onChange={e => setDealForm({ ...dealForm, modelId: e.target.value })}>
                  <option value="">-- Chọn mẫu xe --</option>
                  {models.map(md => <option key={md.id} value={md.id}>{md.name} — {fmtMoney(md.listPrice)}</option>)}
                </select>
              </Field>
              <div className="row">
                <Field label="Tỉnh/TP đăng ký (LPTB & Biển số)">
                  <select value={dealForm.provinceCode} onChange={e => setDealForm({ ...dealForm, provinceCode: e.target.value })}>
                    {provinces.map(p => <option key={p.code} value={p.code}>{p.name} ({p.feeZone})</option>)}
                  </select>
                </Field>
                <Field label="Màu xe"><input value={dealForm.color} onChange={e => setDealForm({ ...dealForm, color: e.target.value })} placeholder="Trắng Ngọc / Đen..." /></Field>
              </div>
              <div className="row">
                <Field label="Giá xe niêm yết (đã gồm VAT)"><input type="number" value={dealForm.price} placeholder={selModel?.listPrice} onChange={e => setDealForm({ ...dealForm, price: e.target.value })} /></Field>
                <Field label="Chiết khấu"><input type="number" value={dealForm.discount} onChange={e => setDealForm({ ...dealForm, discount: e.target.value })} /></Field>
              </div>
              <div className="row">
                <Field label="Đặt cọc"><input type="number" value={dealForm.depositAmount} onChange={e => setDealForm({ ...dealForm, depositAmount: e.target.value })} /></Field>
                <Field label="Phụ kiện 3S"><input type="number" value={dealForm.accessoriesAmount} onChange={e => setDealForm({ ...dealForm, accessoriesAmount: e.target.value })} /></Field>
              </div>
              <div className="row">
                <Field label="Hình thức thanh toán">
                  <select value={dealForm.paymentMethod} onChange={e => setDealForm({ ...dealForm, paymentMethod: e.target.value })}>
                    {PAYMETHODS.map((s, i) => <option key={i} value={i}>{s}</option>)}
                  </select>
                </Field>
                <Field label="Ngày hẹn giao"><input type="date" value={dealForm.expectedDelivery} onChange={e => setDealForm({ ...dealForm, expectedDelivery: e.target.value })} /></Field>
              </div>
              {Number(dealForm.paymentMethod) === 2 && (
                <div className="row">
                  <Field label="Ngân hàng vay"><input value={dealForm.bankName} onChange={e => setDealForm({ ...dealForm, bankName: e.target.value })} /></Field>
                  <Field label="Số tiền vay"><input type="number" value={dealForm.loanAmount} onChange={e => setDealForm({ ...dealForm, loanAmount: e.target.value })} /></Field>
                  <Field label="Kỳ hạn (tháng)"><input type="number" value={dealForm.loanTermMonths} onChange={e => setDealForm({ ...dealForm, loanTermMonths: e.target.value })} /></Field>
                </div>
              )}
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3>2. Dự toán Chi phí Lăn bánh VN 2026</h3>
              <dl className="dl">
                <dt>Giá sau CK (gồm VAT)</dt><dd className="right">{fmtMoney(calcFinal)} <span className="muted">(VAT: {fmtMoney(calcVat)})</span></dd>
                <dt>Lệ phí trước bạ ({isEv ? '0% BEV' : `${Math.round(calcRegRate * 100)}%`})</dt><dd className="right">{fmtMoney(calcRegFee)}</dd>
                <dt>Phí biển số ({selProv.name})</dt><dd className="right">{fmtMoney(calcPlateFee)}</dd>
                <dt>Bảo hiểm + ĐK + ĐB</dt><dd className="right">{fmtMoney(calcInsFee)}</dd>
                <dt>Phụ kiện 3S</dt><dd className="right">{fmtMoney(calcAcc)}</dd>
                <dt style={{ fontWeight: 700 }}>TỔNG LĂN BÁNH</dt><dd className="right" style={{ fontWeight: 800, fontSize: 16, color: 'var(--brand)' }}>{fmtMoney(calcTotal)}</dd>
              </dl>
              <div className="actions" style={{ marginTop: 18 }}>
                <Link to="/deals" className="btn gray sm">Hủy</Link>
                <button type="submit" className="btn sm" disabled={saving}>{saving ? 'Đang tạo…' : 'Tạo Thương vụ →'}</button>
              </div>
            </div>
          </div>
        </form>
      </div>
    )
  }

  if (loading && !d) return <p className="muted">Đang tải chi tiết thương vụ…</p>
  if (err && !d) return <Flash msg={{ ok: false, text: err }} />
  if (!d) return <div className="card"><Link to="/deals" className="btn gray sm">← Quay lại</Link><p className="muted">Không tìm thấy thương vụ.</p></div>

  return (
    <>
      <div className="card">
        <div className="fp-head" style={{ marginBottom: 0 }}>
          <div className="fp-head-left">
            <Link to="/deals" className="btn gray sm">← Quay lại</Link>
            <div>
              <div className="muted" style={{ fontSize: 12 }}>
                <Link to="/deals">Đơn hàng &amp; Hợp đồng</Link> / <strong>{d.code}</strong>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                <h1 style={{ margin: 0 }}>Thương vụ {d.code} — {d.buyerName || d.leadName}</h1>
                <Badge text={d.statusText} css={d.statusCss} />
                <span className="pill">{d.funnelText}</span>
                <span className="pill">{d.paymentMethodText}</span>
              </div>
            </div>
          </div>
          <div className="actions">
            <button className="btn teal sm" onClick={() => api.exportDealProposalPdf(d.id, d.code).catch(e => flash(false, e.message))}>
              In Phiếu chốt Deal (.pdf)
            </button>
            <Link className="btn ghost sm" to={`/handover/${d.id}`}>Mở PDI Giao xe →</Link>
            {d.status === 0 && <button className="btn sm" onClick={() => doDealAction(1)}>Ghi nhận đặt cọc</button>}
          </div>
        </div>
      </div>

      <Flash msg={msg} />

      {/* 4 KPI Cards */}
      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--brand)', fontSize: 19 }}>{fmtMoney(d.totalPayable)}</div>
          <div className="l">Tổng chi phí lăn bánh</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--success)', fontSize: 19 }}>{fmtMoney(d.depositAmount)}</div>
          <div className="l">Đã đặt cọc / thanh toán</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: d.remaining > 0 ? 'var(--warning)' : 'var(--success)', fontSize: 19 }}>{fmtMoney(d.remaining)}</div>
          <div className="l">Còn phải thu</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ fontSize: 16 }}>{d.vin || 'Chưa gán VIN'}</div>
          <div className="l">Biển số: {d.licensePlate || 'Chờ bấm biển'} · PDI {hc ? `${hc.pdiPassedCount}/${hc.pdiTotalCount}` : '—'}</div>
        </div>
      </div>

      {/* 5 Structured Tabs */}
      <div className="fp-tabs" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'info'} className={`fp-tab ${tab === 'info' ? 'active' : ''}`} onClick={() => setTab('info')}>
          1. Thông tin &amp; Chi phí lăn bánh
        </button>
        <button type="button" role="tab" aria-selected={tab === 'acc'} className={`fp-tab ${tab === 'acc' ? 'active' : ''}`} onClick={() => setTab('acc')}>
          2. Phụ kiện &amp; CTKM
        </button>
        <button type="button" role="tab" aria-selected={tab === 'pay'} className={`fp-tab ${tab === 'pay' ? 'active' : ''}`} onClick={() => setTab('pay')}>
          3. Thanh toán &amp; Vay NH ({payments.length}/{loans.length})
        </button>
        <button type="button" role="tab" aria-selected={tab === 'vin'} className={`fp-tab ${tab === 'vin' ? 'active' : ''}`} onClick={() => setTab('vin')}>
          4. Gán VIN &amp; Đăng ký biển
        </button>
        <button type="button" role="tab" aria-selected={tab === 'pdi'} className={`fp-tab ${tab === 'pdi' ? 'active' : ''}`} onClick={() => setTab('pdi')}>
          5. PDI &amp; Bàn giao
        </button>
      </div>

      {/* TAB 1: INFO & ROLLING COST */}
      {tab === 'info' && (
        <div className="card">
          <div className="grid-2">
            <div>
              <h3>Thông tin Hồ sơ &amp; Liên kết Hệ sinh thái</h3>
              <dl className="dl">
                <dt>Khách hàng</dt><dd><Link to={`/leads/${d.leadId}`}><strong>{d.buyerName || d.leadName}</strong></Link> · {d.buyerPhone}</dd>
                <dt>Mẫu xe / Màu</dt><dd>{d.modelName} {d.color ? `· ${d.color}` : ''}</dd>
                <dt>Tỉnh đăng ký</dt><dd>{d.provinceCode || 'HN'}</dd>
                <dt>Giá sau CK (gồm VAT)</dt><dd>{fmtMoney(d.finalPrice)} <span className="muted">(VAT tách: {fmtMoney(d.vatAmount)})</span></dd>
                <dt>LPTB + Biển + BH</dt><dd>{fmtMoney((d.registrationFee || 0) + (d.plateFee || 0) + (d.insuranceAmount || 0))}</dd>
                <dt>Phụ kiện 3S</dt><dd>{fmtMoney(d.accessoriesAmount)}</dd>
                <dt>Hẹn giao xe</dt><dd>{fmtDate(d.expectedDelivery)}</dd>
                {d.deliveredAt && <><dt>Ngày bàn giao</dt><dd>{fmtDateTime(d.deliveredAt)}</dd></>}
                {d.einvoiceNo && <><dt>HĐĐT TT78</dt><dd><span className="pill">{d.einvoiceNo}</span></dd></>}
                {d.insurancePolicyCode && <><dt>Bảo hiểm TNDS</dt><dd>{d.insurancePolicyCode} <span className="muted">(MiniInsurance)</span></dd></>}
                {d.warrantyStampCode && <><dt>Tem chính hãng</dt><dd>{d.warrantyStampCode} <span className="muted">(MiniStamp)</span></dd></>}
                {d.loyaltyInfo && <><dt>Điểm thưởng</dt><dd>{d.loyaltyInfo} <span className="muted">(MiniLoyalty)</span></dd></>}
                {d.cancelReason && <><dt>Lý do hủy</dt><dd style={{ color: 'var(--danger)' }}>{d.cancelReason}</dd></>}
              </dl>

              {(d.status === 0 || d.status === 1) && (
                <div style={{ marginTop: 14 }}>
                  <button type="button" className="btn danger sm" onClick={() => setShowCancel(v => !v)}>
                    {showCancel ? 'Đóng khung Hủy thương vụ' : 'Hủy thương vụ'}
                  </button>
                  {showCancel && (
                    <div className="fp-danger-box">
                      <Field label="Lý do hủy thương vụ *">
                        <textarea rows={2} value={cancelReason} onChange={e => setCancelReason(e.target.value)} placeholder="VD: Khách đổi dòng xe / không đủ điều kiện giải ngân..." />
                      </Field>
                      <div className="actions" style={{ marginTop: 8 }}>
                        <button type="button" className="btn gray xs" onClick={() => setShowCancel(false)}>Hủy bỏ</button>
                        <button type="button" className="btn danger xs" onClick={() => {
                          if (!cancelReason.trim()) { flash(false, 'Cần nhập lý do hủy thương vụ.'); return }
                          doDealAction(3, cancelReason)
                        }}>Xác nhận Hủy</button>
                      </div>
                    </div>
                  )}
                </div>
              )}
            </div>

            <div className="fp-box" style={{ marginBottom: 0 }}>
              <h3>Chỉnh sửa Chi phí Lăn bánh (VN 2026)</h3>
              {d.status === 2 ? (
                <p className="muted">Thương vụ đã bàn giao — không thể sửa giá.</p>
              ) : (
                <form onSubmit={saveDealForm}>
                  <div className="row">
                    <Field label="Tỉnh/TP ĐK">
                      <select value={dealForm.provinceCode} onChange={e => setDealForm({ ...dealForm, provinceCode: e.target.value })}>
                        {provinces.map(p => <option key={p.code} value={p.code}>{p.name} ({p.feeZone})</option>)}
                      </select>
                    </Field>
                    <Field label="Ngày hẹn giao">
                      <input type="date" value={dealForm.expectedDelivery} onChange={e => setDealForm({ ...dealForm, expectedDelivery: e.target.value })} />
                    </Field>
                  </div>
                  <div className="row">
                    <Field label="Giá xe niêm yết"><input type="number" value={dealForm.price} onChange={e => setDealForm({ ...dealForm, price: e.target.value })} /></Field>
                    <Field label="Chiết khấu"><input type="number" value={dealForm.discount} onChange={e => setDealForm({ ...dealForm, discount: e.target.value })} /></Field>
                  </div>
                  <div className="row">
                    <Field label="Đặt cọc"><input type="number" value={dealForm.depositAmount} onChange={e => setDealForm({ ...dealForm, depositAmount: e.target.value })} /></Field>
                    <Field label="Phụ kiện 3S"><input type="number" value={dealForm.accessoriesAmount} onChange={e => setDealForm({ ...dealForm, accessoriesAmount: e.target.value })} /></Field>
                  </div>
                  <div className="row">
                    <Field label="Thanh toán">
                      <select value={dealForm.paymentMethod} onChange={e => setDealForm({ ...dealForm, paymentMethod: e.target.value })}>
                        {PAYMETHODS.map((s, i) => <option key={i} value={i}>{s}</option>)}
                      </select>
                    </Field>
                    <Field label="Màu xe"><input value={dealForm.color} onChange={e => setDealForm({ ...dealForm, color: e.target.value })} /></Field>
                  </div>
                  <div className="muted" style={{ marginTop: 8 }}>Tổng lăn bánh dự tính sau sửa: <strong style={{ color: 'var(--brand)' }}>{fmtMoney(calcTotal)}</strong></div>
                  <div className="actions" style={{ marginTop: 10 }}>
                    <button type="submit" className="btn sm" disabled={saving}>{saving ? 'Đang lưu…' : 'Lưu cập nhật Thương vụ'}</button>
                  </div>
                </form>
              )}
            </div>
          </div>
        </div>
      )}

      {/* TAB 2: ACCESSORIES & PROMOTIONS */}
      {tab === 'acc' && (
        <div className="card">
          <div className="grid-2">
            <div>
              <h3>Gói Phụ kiện 3S lắp đặt ({accessories.length})</h3>
              <div className="fp-box">
                <div><strong>Giá trị phụ kiện hiện tại:</strong> <span style={{ color: 'var(--brand)', fontWeight: 700 }}>{fmtMoney(d.accessoriesAmount)}</span></div>
                <div className="muted" style={{ marginTop: 4 }}>Ghi chú bàn giao phụ kiện: {hc?.accessoriesNote || 'Chưa chọn gói phụ kiện'}</div>
              </div>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Mã gói</th><th>Tên gói phụ kiện 3S</th><th className="right">Giá bán lẻ</th><th className="right">Thêm</th></tr></thead>
                  <tbody>
                    {accessories.length === 0 ? (
                      <tr><td colSpan={4} className="muted">Chưa có danh mục gói phụ kiện.</td></tr>
                    ) : accessories.map(a => (
                      <tr key={a.id}>
                        <td><span className="pill">{a.packageCode}</span></td>
                        <td><strong>{a.packageName}</strong></td>
                        <td className="right">{fmtMoney(a.retailPrice)}</td>
                        <td className="right">
                          <button type="button" className="btn xs ghost" disabled={d.status === 2} onClick={() => doAddAccessoryPackage(a)}>+ Gắn vào xe</button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            <div>
              <h3>Chương trình Khuyến mãi (CTKM) đang áp dụng ({promotions.length})</h3>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Mã CTKM</th><th>Tên chương trình</th><th className="right">Mức ưu đãi</th></tr></thead>
                  <tbody>
                    {promotions.length === 0 ? (
                      <tr><td colSpan={3} className="muted">Chưa có chương trình khuyến mãi đang chạy.</td></tr>
                    ) : promotions.map(p => (
                      <tr key={p.id}>
                        <td><span className="pill">{p.promoCode || p.code}</span></td>
                        <td><strong>{p.promoName || p.name}</strong><div className="muted" style={{ fontSize: 11.5 }}>{p.description || 'Áp dụng tại Showroom 3S'}</div></td>
                        <td className="right"><strong>{p.discountType === 'Percent' ? `${p.discountValue || 0}%` : fmtMoney(p.discountValue || 0)}</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* TAB 3: PAYMENTS & BANK LOANS */}
      {tab === 'pay' && (
        <div className="card">
          <div className="grid-2">
            <div>
              <h3>Phiếu thu &amp; Đối soát VietQR ({payments.length})</h3>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Số Phiếu</th><th>Loại / PT</th><th className="right">Số tiền</th><th>Đối soát</th><th className="right">Xử lý</th></tr></thead>
                  <tbody>
                    {payments.length === 0 ? (
                      <tr><td colSpan={5} className="muted">Chưa có phiếu thu cho thương vụ này.</td></tr>
                    ) : payments.map(p => (
                      <tr key={p.id}>
                        <td><strong>{p.receiptNo}</strong><div className="muted" style={{ fontSize: 11 }}>{p.bankRefNo || '—'}</div></td>
                        <td><Badge text={p.receiptType} css={p.receiptType === 'Refund' ? 'danger' : 'primary'} /> <span className="muted">{p.paymentMethod}</span></td>
                        <td className="right"><strong>{fmtMoney(p.amount)}</strong></td>
                        <td><Badge text={p.verificationStatus} css={p.verificationStatus === 'Verified' ? 'success' : 'warning'} /></td>
                        <td className="right">
                          {p.verificationStatus !== 'Verified' ? (
                            <button type="button" className="btn xs" onClick={() => handleVerifyPayment(p)}>Xác nhận</button>
                          ) : <span className="muted">Đã duyệt</span>}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              {d.status !== 3 && (
                <form className="fp-box" onSubmit={handleCreatePayment}>
                  <h3 style={{ marginTop: 0 }}>Lập Phiếu thu mới &amp; Mã VietQR</h3>
                  <div className="row">
                    <Field label="Loại phiếu">
                      <select value={payForm.receiptType} onChange={e => setPayForm({ ...payForm, receiptType: e.target.value })}>
                        <option value="Deposit">Deposit (Đặt cọc)</option>
                        <option value="Counterpart">Counterpart (Đối ứng)</option>
                        <option value="BankDisbursement">BankDisbursement (Giải ngân)</option>
                        <option value="TradeInOffset">TradeInOffset (Đổi xe cũ)</option>
                      </select>
                    </Field>
                    <Field label="Phương thức">
                      <select value={payForm.paymentMethod} onChange={e => setPayForm({ ...payForm, paymentMethod: e.target.value })}>
                        <option value="VietQR">VietQR</option>
                        <option value="Chuyển khoản NH">Chuyển khoản NH</option>
                        <option value="Tiền mặt">Tiền mặt</option>
                        <option value="Thẻ POS">Thẻ POS</option>
                      </select>
                    </Field>
                  </div>
                  <div className="row">
                    <Field label="Số tiền (đ) *"><input type="number" required min={1000} value={payForm.amount} onChange={e => setPayForm({ ...payForm, amount: e.target.value })} /></Field>
                    <Field label="Mã FT / RefNo"><input value={payForm.bankRefNo} onChange={e => setPayForm({ ...payForm, bankRefNo: e.target.value })} /></Field>
                  </div>
                  {(payForm.paymentMethod === 'VietQR' || payForm.paymentMethod === 'Chuyển khoản NH') && (
                    <div style={{ background: '#f0f9ff', border: '1px solid #bae6fd', borderRadius: 10, padding: 10, display: 'flex', gap: 10, alignItems: 'center', marginTop: 8 }}>
                      <svg width="56" height="56" viewBox="0 0 64 64" aria-label="VietQR Showroom">
                        <rect width="64" height="64" rx="6" fill="#fff" stroke="#0284c7" strokeWidth="2" />
                        <rect x="8" y="8" width="16" height="16" fill="#0f172a" />
                        <rect x="40" y="8" width="16" height="16" fill="#0f172a" />
                        <rect x="8" y="40" width="16" height="16" fill="#0f172a" />
                        <rect x="28" y="28" width="8" height="8" fill="#0284c7" />
                        <rect x="40" y="34" width="14" height="6" fill="#0f172a" />
                        <rect x="30" y="42" width="18" height="14" fill="#0f172a" />
                      </svg>
                      <div style={{ fontSize: 12 }}>
                        <div style={{ fontWeight: 700, color: '#0369a1' }}>VietQR Thu cọc Showroom 3S · Techcombank 1903888999002</div>
                        <div>Số tiền: <strong>{fmtMoney(Number(payForm.amount) || 0)}</strong> · ND: <strong>COC {d.code}</strong></div>
                      </div>
                    </div>
                  )}
                  <div className="actions" style={{ marginTop: 10 }}>
                    <button type="submit" className="btn sm">Lưu Phiếu thu</button>
                  </div>
                </form>
              )}
            </div>

            <div>
              <h3>Hồ sơ Vay &amp; Bảo lãnh Ngân hàng ({loans.length})</h3>
              <div className="table-wrap">
                <table>
                  <thead><tr><th>Mã HS</th><th>Ngân hàng</th><th className="right">Số tiền vay</th><th>Trạng thái</th><th className="right">Xử lý</th></tr></thead>
                  <tbody>
                    {loans.length === 0 ? (
                      <tr><td colSpan={5} className="muted">Chưa có hồ sơ vay NH cho thương vụ này.</td></tr>
                    ) : loans.map(l => (
                      <tr key={l.id}>
                        <td><strong>{l.loanNo}</strong><div className="muted" style={{ fontSize: 11 }}>{l.guaranteeNo || 'Chưa có BL'}</div></td>
                        <td>{l.bankName}<div className="muted" style={{ fontSize: 11 }}>{l.termMonths}T · {l.interestRatePct}%</div></td>
                        <td className="right"><strong>{fmtMoney(l.loanAmount)}</strong></td>
                        <td><Badge text={l.status} css={LOAN_CSS[l.status] || 'secondary'} /></td>
                        <td className="right">
                          <div className="actions">
                            {l.status === 'Submitted' && <button type="button" className="btn ghost xs" onClick={() => setLoanAct({ id: l.id, loanNo: l.loanNo, status: 'Appraised', guaranteeNo: '', rejectReason: '' })}>Thẩm định</button>}
                            {(l.status === 'Submitted' || l.status === 'Appraised') && <button type="button" className="btn teal xs" onClick={() => setLoanAct({ id: l.id, loanNo: l.loanNo, status: 'GuaranteeIssued', guaranteeNo: `BL-${l.bankCode}-${d.code}`, rejectReason: '' })}>Bảo lãnh</button>}
                            {(l.status === 'GuaranteeIssued' || l.status === 'Appraised') && <button type="button" className="btn xs" onClick={() => setLoanAct({ id: l.id, loanNo: l.loanNo, status: 'Disbursed', guaranteeNo: l.guaranteeNo || `BL-${d.code}`, rejectReason: '' })}>Giải ngân</button>}
                            {l.status !== 'Disbursed' && l.status !== 'Rejected' && <button type="button" className="btn danger xs" onClick={() => setLoanAct({ id: l.id, loanNo: l.loanNo, status: 'Rejected', guaranteeNo: '', rejectReason: '' })}>Từ chối</button>}
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>

              {loanAct && (
                <form className="fp-box" onSubmit={handleTransitionLoan}>
                  <h3 style={{ marginTop: 0 }}>Cập nhật Tín dụng {loanAct.loanNo} → {loanAct.status}</h3>
                  {loanAct.status === 'Rejected' ? (
                    <Field label="Lý do từ chối *"><textarea required rows={2} value={loanAct.rejectReason} onChange={e => setLoanAct({ ...loanAct, rejectReason: e.target.value })} /></Field>
                  ) : (
                    <Field label="Số Thư bảo lãnh NH"><input value={loanAct.guaranteeNo} onChange={e => setLoanAct({ ...loanAct, guaranteeNo: e.target.value })} /></Field>
                  )}
                  <div className="actions" style={{ marginTop: 8 }}>
                    <button type="button" className="btn gray xs" onClick={() => setLoanAct(null)}>Hủy</button>
                    <button type="submit" className="btn xs">Xác nhận</button>
                  </div>
                </form>
              )}

              {d.status !== 3 && (
                <form className="fp-box" onSubmit={handleCreateLoan}>
                  <h3 style={{ marginTop: 0 }}>Nộp Hồ sơ Vay Ngân hàng</h3>
                  <div className="row">
                    <Field label="Ngân hàng">
                      <select value={loanForm.bankCode} onChange={e => setLoanForm({ ...loanForm, bankCode: e.target.value })}>
                        <option value="TCB">Techcombank Auto</option>
                        <option value="VCB">Vietcombank</option>
                        <option value="VPB">VPBank Auto</option>
                        <option value="BIDV">BIDV</option>
                        <option value="VIB">VIB Auto</option>
                      </select>
                    </Field>
                    <Field label="Số tiền vay (đ) *"><input type="number" required min={1000000} value={loanForm.loanAmount} onChange={e => setLoanForm({ ...loanForm, loanAmount: e.target.value })} /></Field>
                  </div>
                  <div className="row">
                    <Field label="Kỳ hạn (tháng)"><input type="number" value={loanForm.termMonths} onChange={e => setLoanForm({ ...loanForm, termMonths: e.target.value })} /></Field>
                    <Field label="Lãi suất (%/năm)"><input type="number" step="0.1" value={loanForm.interestRatePct} onChange={e => setLoanForm({ ...loanForm, interestRatePct: e.target.value })} /></Field>
                  </div>
                  <div className="actions" style={{ marginTop: 10 }}>
                    <button type="submit" className="btn sm">Nộp Hồ sơ Vay</button>
                  </div>
                </form>
              )}
            </div>
          </div>
        </div>
      )}

      {/* TAB 4: ASSIGN VIN / SWAP VIN / PLATE REGISTRATION */}
      {tab === 'vin' && (
        <div className="card">
          <div className="grid-2">
            <form className="fp-box" style={{ marginBottom: 0 }} onSubmit={handleAssignVin}>
              <h3 style={{ marginTop: 0 }}>1. Gán / Cập nhật Định danh xe (VIN · Máy · Khung)</h3>
              <Field label="Số VIN *"><input required value={assignForm.vin} onChange={e => setAssignForm({ ...assignForm, vin: e.target.value })} placeholder="KMH..." /></Field>
              <div className="row">
                <Field label="Số máy"><input value={assignForm.engineNo} onChange={e => setAssignForm({ ...assignForm, engineNo: e.target.value })} /></Field>
                <Field label="Số khung"><input value={assignForm.chassisNo} onChange={e => setAssignForm({ ...assignForm, chassisNo: e.target.value })} /></Field>
              </div>
              <div className="row">
                <Field label="Màu xe"><input value={assignForm.color} onChange={e => setAssignForm({ ...assignForm, color: e.target.value })} /></Field>
                <Field label="Biển số"><input value={assignForm.licensePlate} onChange={e => setAssignForm({ ...assignForm, licensePlate: e.target.value })} /></Field>
              </div>
              <div className="actions" style={{ marginTop: 10 }}>
                <button type="submit" className="btn sm" disabled={d.status === 2 || d.status === 3}>Lưu định danh VIN</button>
              </div>
            </form>

            <div>
              <form className="fp-box" onSubmit={handleSwapVin}>
                <h3 style={{ marginTop: 0 }}>2. Đổi VIN nhanh từ Kho xe ({availableUnits.length} xe khả dụng)</h3>
                <div className="muted" style={{ fontSize: 12, marginBottom: 8 }}>
                  VIN hiện tại (<strong>{d.vin || 'Chưa gán'}</strong>) sẽ được trả về <strong>InStock</strong> và reset cờ PDI để KTV kiểm định lại.
                </div>
                <Field label="Chọn xe sẵn kho">
                  <select value={swapForm.newVin} onChange={e => setSwapForm({ ...swapForm, newVin: e.target.value })}>
                    <option value="">-- Chọn hoặc nhập tay VIN mới --</option>
                    {availableUnits.map(u => <option key={u.vin} value={u.vin}>{u.vin} · {u.modelName} ({u.exteriorColor}) — {u.branchCode}</option>)}
                  </select>
                </Field>
                <div className="row">
                  <Field label="Số VIN mới *"><input required value={swapForm.newVin} onChange={e => setSwapForm({ ...swapForm, newVin: e.target.value })} /></Field>
                  <Field label="Lý do đổi VIN *"><input required value={swapForm.reason} onChange={e => setSwapForm({ ...swapForm, reason: e.target.value })} placeholder="Khách đổi màu..." /></Field>
                </div>
                <div className="actions" style={{ marginTop: 10 }}>
                  <button type="submit" className="btn warn sm" disabled={!d.vin || d.status !== 1}>Xác nhận Đổi VIN</button>
                </div>
              </form>

              <form className="fp-box" style={{ marginBottom: 0 }} onSubmit={handleSavePlate}>
                <h3 style={{ marginTop: 0 }}>3. Đăng ký Biển số TT79 &amp; HĐĐT TT78</h3>
                <div className="row">
                  <Field label="Biển số đăng ký TT79 *"><input required value={plateForm.licensePlate} onChange={e => setPlateForm({ ...plateForm, licensePlate: e.target.value })} placeholder="VD: 30K-889.99" /></Field>
                  <Field label="Số HĐĐT TT78"><input value={plateForm.einvoiceNo} onChange={e => setPlateForm({ ...plateForm, einvoiceNo: e.target.value })} placeholder="HD-..." /></Field>
                </div>
                <div className="actions" style={{ marginTop: 10 }}>
                  <button type="submit" className="btn teal sm">Lưu Biển số &amp; HĐĐT</button>
                </div>
              </form>
            </div>
          </div>
        </div>
      )}

      {/* TAB 5: PDI & HANDOVER */}
      {tab === 'pdi' && (
        <div className="card">
          {hc ? (
            <>
              <div className="fp-box">
                <div className="row" style={{ marginBottom: 8 }}>
                  <div style={{ flex: 1 }}>
                    <h3 style={{ margin: 0 }}>Tiến độ Kiểm tra PDI &amp; Bàn giao xe: {hc.pdiPassedCount}/{hc.pdiTotalCount} hạng mục</h3>
                    <div className="muted" style={{ fontSize: 12 }}>
                      KTV kiểm định: <strong>{hc.pdiInspector || 'Chưa phân công'}</strong> · Khách ký nhận: <strong>{hc.customerSignOffName || 'Chưa ký'}</strong>
                    </div>
                  </div>
                  <Badge text={hc.isReady ? 'Đủ điều kiện giao xe' : 'Còn điều kiện chờ'} css={hc.isReady ? 'success' : 'warning'} />
                  <Link className="btn sm" to={`/handover/${d.id}`}>Mở Checklist 20 hạng mục PDI &amp; Bàn giao →</Link>
                </div>
                {!hc.isReady && hc.blockingReasons?.length > 0 && (
                  <div className="flash err" style={{ marginBottom: 0 }}>
                    <strong>Cổng chặn giao xe:</strong> {hc.blockingReasons.join(' · ')}
                  </div>
                )}
              </div>

              <div className="actions" style={{ justifyContent: 'flex-start', marginBottom: 14 }}>
                {d.status === 1 && (
                  <button type="button" className="btn sm" disabled={!d.vin || !hc.isReady} onClick={completeDeliveryGuard}>
                    Hoàn tất Giao xe (Guard PDI) &amp; Kích hoạt Fleet
                  </button>
                )}
              </div>

              <CrossAppDiagram integrations={hc.integrations} deal={d} />
            </>
          ) : (
            <p className="muted">Chưa khởi tạo hồ sơ PDI cho thương vụ này.</p>
          )}
        </div>
      )}
    </>
  )
}
