import React, { useEffect, useState } from 'react'
import { api, fmtMoney } from '../api'
import { Badge, Field, Flash } from '../components/Common'

export default function CalculatorPage({ orgVersion, notify }) {
  const [presets, setPresets] = useState(null)
  const [form, setForm] = useState({
    modelId: '',
    listPrice: 940000000,
    discount: 15000000,
    accessoriesAmount: 10000000,
    provinceCode: 'HN',
    fuelType: 'Xăng',
    seats: 5,
    isCorporate: false,
    includePhysicalInsurance: true,
    downPaymentMode: 'percent',
    downPaymentPercent: 20,
    downPaymentAmount: 200000000,
    bankCode: 'TCB',
    annualInterestRate: 7.9,
    termMonths: 60
  })
  const [sim, setSim] = useState(null)
  const [tab, setTab] = useState('reducing') // reducing | annuity
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api.calculatorPresets().then(r => {
      setPresets(r.data)
      const firstModel = r.data.models?.[1] || r.data.models?.[0]
      if (firstModel) {
        const init = {
          ...form,
          modelId: firstModel.id,
          listPrice: firstModel.listPrice,
          fuelType: firstModel.fuelType || 'Xăng',
          seats: firstModel.seats || 5
        }
        setForm(init)
        runSim(init)
      }
    }).catch(e => setErr(e.message))
  }, [orgVersion])

  const runSim = async (payload = form) => {
    setBusy(true); setErr('')
    try {
      const req = {
        ...payload,
        modelId: payload.modelId ? Number(payload.modelId) : null,
        listPrice: Number(payload.listPrice) || 0,
        discount: Number(payload.discount) || 0,
        accessoriesAmount: Number(payload.accessoriesAmount) || 0,
        seats: Number(payload.seats) || 5,
        downPaymentPercent: Number(payload.downPaymentPercent) || 0,
        downPaymentAmount: Number(payload.downPaymentAmount) || 0,
        annualInterestRate: Number(payload.annualInterestRate) || 0,
        termMonths: Number(payload.termMonths) || 60
      }
      const res = await api.simulateLoan(req)
      setSim(res.data)
    } catch (e) { setErr(e.message) }
    finally { setBusy(false) }
  }

  const onModelChange = (mid) => {
    const m = presets?.models?.find(x => x.id === Number(mid))
    const next = {
      ...form,
      modelId: mid,
      listPrice: m ? m.listPrice : form.listPrice,
      fuelType: m?.fuelType || 'Xăng',
      seats: m?.seats || 5
    }
    setForm(next)
    runSim(next)
  }

  const onBankChange = (bcode) => {
    const b = presets?.banks?.find(x => x.code === bcode)
    const next = { ...form, bankCode: bcode, annualInterestRate: b ? b.defaultAnnualRate : form.annualInterestRate }
    setForm(next)
    runSim(next)
  }

  const up = (k, v) => setForm({ ...form, [k]: v })

  const exportParams = () => ({
    modelId: form.modelId || undefined,
    listPrice: form.listPrice,
    discount: form.discount,
    accessoriesAmount: form.accessoriesAmount,
    provinceCode: form.provinceCode,
    fuelType: form.fuelType,
    seats: form.seats,
    isCorporate: form.isCorporate,
    includePhysicalInsurance: form.includePhysicalInsurance,
    downPaymentMode: form.downPaymentMode,
    downPaymentPercent: form.downPaymentPercent,
    downPaymentAmount: form.downPaymentAmount,
    bankCode: form.bankCode,
    annualInterestRate: form.annualInterestRate,
    termMonths: form.termMonths
  })

  if (!presets) return <p className="muted">Đang tải cấu hình thuế &amp; ngân hàng VN 2026…</p>

  const activeRows = sim ? (tab === 'reducing' ? sim.reducingSchedule : sim.annuitySchedule) : []

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Dự toán Lăn bánh VN 2026 &amp; Tính Trả góp Ngân hàng</h1>
        <div className="sp" />
        <button className="btn teal sm" onClick={() => api.exportCalculatorExcel(exportParams()).catch(e => notify(false, e.message))}>
          Xuất Lịch trả nợ (.xlsx)
        </button>
        <button className="btn blue sm" onClick={() => api.exportCalculatorPdf(exportParams()).catch(e => notify(false, e.message))}>
          In Bảng tính Trả góp (.pdf)
        </button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid-2">
        <div className="card">
          <h2>1. Thông số Xe, Tỉnh đăng ký &amp; Gói vay</h2>
          <div className="row">
            <Field label="Chọn mẫu xe">
              <select value={form.modelId} onChange={e => onModelChange(e.target.value)}>
                <option value="">— Xe tùy chỉnh —</option>
                {presets.models.map(m => (
                  <option key={m.id} value={m.id}>{m.name} ({m.fuelType}) — {fmtMoney(m.listPrice)}</option>
                ))}
              </select>
            </Field>
            <Field label="Tỉnh/TP đăng ký (LPTB &amp; Biển số)">
              <select value={form.provinceCode} onChange={e => { const n = { ...form, provinceCode: e.target.value }; setForm(n); runSim(n) }}>
                {presets.provinces.map(p => <option key={p.code} value={p.code}>{p.name} — {p.feeZone}</option>)}
              </select>
            </Field>
          </div>

          <div className="row">
            <Field label="Giá niêm yết (đã gồm VAT)"><input type="number" value={form.listPrice} onChange={e => up('listPrice', e.target.value)} /></Field>
            <Field label="Chiết khấu / Ưu đãi"><input type="number" value={form.discount} onChange={e => up('discount', e.target.value)} /></Field>
            <Field label="Phụ kiện thêm"><input type="number" value={form.accessoriesAmount} onChange={e => up('accessoriesAmount', e.target.value)} /></Field>
          </div>

          <div className="row">
            <Field label="Loại nhiên liệu">
              <select value={form.fuelType} onChange={e => up('fuelType', e.target.value)}>
                <option value="Xăng">Xăng</option>
                <option value="Dầu">Dầu</option>
                <option value="Hybrid">Hybrid</option>
                <option value="Điện">Điện BEV (0% LPTB NĐ 51/2025)</option>
              </select>
            </Field>
            <Field label="Số chỗ ngồi"><input type="number" value={form.seats} onChange={e => up('seats', e.target.value)} /></Field>
            <Field label="Ngân hàng đối tác">
              <select value={form.bankCode} onChange={e => onBankChange(e.target.value)}>
                {presets.banks.map(b => <option key={b.code} value={b.code}>{b.name} ({b.defaultAnnualRate}%/năm)</option>)}
              </select>
            </Field>
          </div>

          <div className="row">
            <Field label="Kiểu trả trước">
              <select value={form.downPaymentMode} onChange={e => up('downPaymentMode', e.target.value)}>
                <option value="percent">Theo % giá xe</option>
                <option value="vnd">Theo số tiền VNĐ</option>
              </select>
            </Field>
            {form.downPaymentMode === 'percent' ? (
              <Field label="Trả trước (%)"><input type="number" min={0} max={95} value={form.downPaymentPercent} onChange={e => up('downPaymentPercent', e.target.value)} /></Field>
            ) : (
              <Field label="Số tiền trả trước (VNĐ)"><input type="number" value={form.downPaymentAmount} onChange={e => up('downPaymentAmount', e.target.value)} /></Field>
            )}
            <Field label="Lãi suất (%/năm)"><input type="number" step="0.1" value={form.annualInterestRate} onChange={e => up('annualInterestRate', e.target.value)} /></Field>
            <Field label="Kỳ hạn vay (tháng)">
              <select value={form.termMonths} onChange={e => up('termMonths', e.target.value)}>
                {[12, 24, 36, 48, 60, 72, 84, 96].map(m => <option key={m} value={m}>{m} tháng ({m / 12} năm)</option>)}
              </select>
            </Field>
          </div>

          <div className="row" style={{ marginTop: 10 }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: 6, margin: 0, flex: 'none' }}>
              <input type="checkbox" checked={form.includePhysicalInsurance} onChange={e => up('includePhysicalInsurance', e.target.checked)} />
              Gồm Bảo hiểm vật chất (1.4%)
            </label>
            <label style={{ display: 'flex', alignItems: 'center', gap: 6, margin: 0, flex: 'none' }}>
              <input type="checkbox" checked={form.isCorporate} onChange={e => up('isCorporate', e.target.checked)} />
              Đăng ký Doanh nghiệp (Đường bộ 2.16tr/năm)
            </label>
            <div className="sp" />
            <button className="btn sm" style={{ flex: 'none' }} disabled={busy} onClick={() => runSim(form)}>
              {busy ? 'Đang tính…' : 'Tính toán ngay'}
            </button>
          </div>
        </div>

        {sim && (
          <div className="card">
            <div className="row" style={{ marginBottom: 8 }}>
              <h2 style={{ margin: 0, flex: 1 }}>2. Chiết tính Lăn bánh &amp; Phương án Vay</h2>
              {sim.rolling.isElectricBev && <Badge text="Miễn 0% LPTB Xe điện BEV" css="success" />}
            </div>
            <dl className="dl">
              <dt>Giá xe sau CK (đã gồm VAT)</dt>
              <dd>{fmtMoney(sim.rolling.finalPrice)} <span className="muted">(VAT tách ra 10%/1.10: {fmtMoney(sim.rolling.extractedVat)})</span></dd>
              <dt>Lệ phí trước bạ ({Math.round(sim.rolling.registrationRate * 1000) / 10}%)</dt>
              <dd>{fmtMoney(sim.rolling.registrationFee)} <span className="muted">({sim.rolling.provinceName})</span></dd>
              <dt>Phí biển số ({sim.rolling.feeZone})</dt>
              <dd>{fmtMoney(sim.rolling.plateFee)}</dd>
              <dt>Đăng kiểm + Đường bộ + TNDS</dt>
              <dd>{fmtMoney(sim.rolling.inspectionFee + sim.rolling.roadFee + sim.rolling.tndsFee)}</dd>
              <dt>BH vật chất + Phụ kiện</dt>
              <dd>{fmtMoney(sim.rolling.physicalInsuranceFee + sim.rolling.accessoriesAmount)}</dd>
              <dt style={{ fontWeight: 700 }}>TỔNG LĂN BÁNH</dt>
              <dd style={{ fontWeight: 700, color: 'var(--brand)', fontSize: 16 }}>{fmtMoney(sim.rolling.totalRollingPayable)}</dd>
              <dt>Trả trước tiền xe ({sim.downPaymentPercent}%)</dt>
              <dd>{fmtMoney(sim.downPaymentAmount)}</dd>
              <dt>Số tiền vay ngân hàng</dt>
              <dd><strong>{fmtMoney(sim.loanAmount)}</strong> ({sim.bankName})</dd>
              <dt style={{ fontWeight: 700 }}>Tổng tiền chuẩn bị ban đầu</dt>
              <dd style={{ fontWeight: 700, color: 'var(--warning)' }}>{fmtMoney(sim.initialCashRequired)} <span className="muted">(Trả trước + toàn bộ phí ĐK)</span></dd>
              <dt>Tháng đầu (Dư nợ giảm dần)</dt>
              <dd><strong>{fmtMoney(sim.firstMonthReducingPayment)}</strong> · Tổng lãi: {fmtMoney(sim.totalInterestReducing)}</dd>
              <dt>Trả đều hàng tháng (Annuity)</dt>
              <dd><strong>{fmtMoney(sim.monthlyAnnuityPayment)}</strong> · Tổng lãi: {fmtMoney(sim.totalInterestAnnuity)}</dd>
            </dl>
            <div className="muted" style={{ fontSize: 12, marginTop: 8 }}>{sim.rolling.legalNote}</div>
          </div>
        )}
      </div>

      {sim && (
        <div className="card">
          <div className="toolbar" style={{ marginBottom: 10 }}>
            <h2 style={{ margin: 0 }}>3. Bảng Lịch trả nợ Chi tiết ({sim.termMonths} kỳ)</h2>
            <div className="sp" />
            <button className={`btn sm ${tab === 'reducing' ? '' : 'gray'}`} onClick={() => setTab('reducing')}>
              Dư nợ giảm dần ({fmtMoney(sim.firstMonthReducingPayment)} → {fmtMoney(sim.lastMonthReducingPayment)})
            </button>
            <button className={`btn sm ${tab === 'annuity' ? '' : 'gray'}`} onClick={() => setTab('annuity')}>
              Trả đều hàng tháng / Annuity ({fmtMoney(sim.monthlyAnnuityPayment)}/tháng)
            </button>
          </div>
          <div className="table-wrap" style={{ maxHeight: 420, overflowY: 'auto' }}>
            <table>
              <thead>
                <tr>
                  <th>Kỳ</th>
                  <th className="right">Dư nợ đầu kỳ</th>
                  <th className="right">Trả gốc</th>
                  <th className="right">Trả lãi</th>
                  <th className="right">Tổng trả hàng tháng</th>
                  <th className="right">Dư nợ cuối kỳ</th>
                </tr>
              </thead>
              <tbody>
                {activeRows.map(r => (
                  <tr key={r.month}>
                    <td><strong>Tháng {r.month}</strong></td>
                    <td className="right">{fmtMoney(r.openingBalance)}</td>
                    <td className="right">{fmtMoney(r.principalPayment)}</td>
                    <td className="right">{fmtMoney(r.interestPayment)}</td>
                    <td className="right"><strong>{fmtMoney(r.totalPayment)}</strong></td>
                    <td className="right">{fmtMoney(r.closingBalance)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </>
  )
}
