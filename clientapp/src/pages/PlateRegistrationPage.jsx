import React, { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtMoney } from '../api'
import { Badge, Field, Flash, Modal } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function PlateRegistrationPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [deals, setDeals] = useState([])
  const [q, setQ] = useState('')
  const [loading, setLoading] = useState(true)
  const [err, setErr] = useState('')
  const [plateModal, setPlateModal] = useState(null)
  const [plateForm, setPlateForm] = useState({ licensePlate: '', einvoiceNo: '' })

  const loadDeals = async () => {
    setLoading(true); setErr('')
    try {
      const res = await api.deals(null, q, 1, 100)
      setDeals((res.data?.items || []).filter(d => d.status !== 3))
    } catch (e) { setErr(e.message) }
    finally { setLoading(false) }
  }

  useEffect(() => { loadDeals() }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Theo dõi Thanh toán đủ, LPTB & Đăng ký Biển số TT79',
      subtitle: `Tổng ${deals.length} hồ sơ hiệu lực · Còn nợ: ${deals.filter(d => d.remaining > 0).length} · Chờ biển: ${deals.filter(d => !d.licensePlate).length}`,
      columns: ['Mã Deal', 'Khách hàng', 'Mẫu xe', 'Số VIN', 'Tổng lăn bánh', 'Còn phải thu', 'LPTB & Phí biển', 'HĐĐT TT78', 'Biển số TT79', 'Trạng thái'],
      rows: deals.map(d => [d.code, d.buyerName || d.leadName, d.modelName, d.vin || '—', d.totalPayable, d.remaining, (d.registrationFee || 0) + (d.plateFee || 0), d.einvoiceNo || 'Chưa xuất', d.licensePlate || 'Chờ bấm biển', d.statusText])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BienSoTT79-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BienSoTT79-${today}.pdf` })
    }
  }, [deals])

  const openPlate = (d) => {
    setPlateModal(d)
    setPlateForm({
      licensePlate: d.licensePlate || '',
      einvoiceNo: d.einvoiceNo || `HD-${d.code}`
    })
  }

  const handleSavePlate = async (e) => {
    e.preventDefault()
    if (!plateModal) return
    try {
      const res = await api.registerDealPlate(plateModal.id, {
        licensePlate: plateForm.licensePlate,
        einvoiceNo: plateForm.einvoiceNo,
        actor: 'Kế toán Showroom'
      })
      notify(true, res.data.msg)
      setPlateModal(null)
      loadDeals()
    } catch (ex) { notify(false, ex.message) }
  }

  const quickCollectRemaining = async (d) => {
    if (d.remaining <= 0) return
    try {
      const rec = await api.createPayment(d.id, {
        receiptType: 'Counterpart',
        paymentMethod: 'VietQR',
        amount: d.remaining,
        bankRefNo: `TT-${d.code}`,
        note: 'Thu đủ phần tiền còn lại trước khi đăng ký biển số'
      })
      await api.verifyPayment(rec.data.id, 'Kế toán Showroom')
      notify(true, `Đã lập & đối soát thu đủ ${fmtMoney(d.remaining)} cho ${d.code}`)
      loadDeals()
    } catch (ex) { notify(false, ex.message) }
  }

  const pendingPayment = deals.filter(d => d.remaining > 0).length
  const missingPlate = deals.filter(d => !d.licensePlate).length

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>B6 · Thanh toán Đủ &amp; Đăng ký Biển số TT79 (Kế toán)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>
            Bấm vào hồ sơ xe để mở trang chi tiết Bảng kê LPTB, Lộ trình Đăng kiểm · Bấm biển TT79 · Cavet và cập nhật trạng thái
          </div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 210 }} placeholder="Tìm Deal, Khách, VIN, Biển số…" value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && loadDeals()} />
        <button className="btn ghost sm" onClick={loadDeals}>Tìm</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi">
          <div className="v" style={{ color: pendingPayment > 0 ? 'var(--warning)' : 'var(--success)' }}>{pendingPayment}</div>
          <div className="l">Hồ sơ còn công nợ chưa thu đủ</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: missingPlate > 0 ? 'var(--brand)' : 'var(--success)' }}>{missingPlate}</div>
          <div className="l">Hồ sơ chờ cấp Biển số TT79</div>
        </div>
        <div className="kpi">
          <div className="v" style={{ color: 'var(--success)' }}>{deals.filter(d => d.licensePlate).length}</div>
          <div className="l">Xe đã ra Biển số</div>
        </div>
      </div>

      {loading ? <p className="muted">Đang tải hồ sơ thanh toán &amp; đăng ký biển số…</p> : (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Mã Deal</th>
                <th>Khách hàng</th>
                <th>Mẫu xe / VIN</th>
                <th className="right">Tổng lăn bánh</th>
                <th className="right">Còn phải thu</th>
                <th className="right">LPTB &amp; Phí biển</th>
                <th>HĐĐT TT78</th>
                <th>Biển số TT79</th>
                <th>Trạng thái</th>
                <th className="right">Thao tác Kế toán</th>
              </tr>
            </thead>
            <tbody>
              {deals.map(d => (
                <tr key={d.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/plate-registration/${d.id}`)}>
                  <td>
                    <Link to={`/plate-registration/${d.id}`} onClick={e => e.stopPropagation()}><strong>{d.code}</strong></Link>
                  </td>
                  <td><strong>{d.buyerName || d.leadName}</strong><div className="muted" style={{ fontSize: 11 }}>{d.buyerPhone}</div></td>
                  <td>{d.modelName}<div className="muted" style={{ fontSize: 11 }}>{d.vin || 'Chưa gán VIN'}</div></td>
                  <td className="right">{fmtMoney(d.totalPayable)}</td>
                  <td className="right">
                    <strong style={{ color: d.remaining > 0 ? 'var(--danger)' : 'var(--success)' }}>{fmtMoney(d.remaining)}</strong>
                  </td>
                  <td className="right">{fmtMoney((d.registrationFee || 0) + (d.plateFee || 0))}</td>
                  <td>{d.einvoiceNo ? <span className="pill">{d.einvoiceNo}</span> : <span className="muted">Chưa xuất</span>}</td>
                  <td>{d.licensePlate ? <Badge text={d.licensePlate} css="success" /> : <Badge text="Chờ bấm biển" css="warning" />}</td>
                  <td><Badge text={d.statusText} css={d.statusCss} /></td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="actions">
                      <Link className="btn xs" to={`/plate-registration/${d.id}`}>Chi tiết →</Link>
                      {d.remaining > 0 && (
                        <button type="button" className="btn xs warn" onClick={() => quickCollectRemaining(d)}>Thu đủ &amp; Đối soát</button>
                      )}
                      <button type="button" className="btn xs ghost" onClick={() => openPlate(d)}>
                        {d.licensePlate ? 'Sửa Biển số' : 'Cập nhật Biển số'}
                      </button>
                      <Link className="btn xs ghost" to={`/handover/${d.id}`}>Lễ Giao xe →</Link>
                    </div>
                  </td>
                </tr>
              ))}
              {deals.length === 0 && <tr><td colSpan={10} className="muted" style={{ padding: 20 }}>Chưa có thương vụ nào.</td></tr>}
            </tbody>
          </table>
        </div>
      )}

      {plateModal && (
        <Modal title={`Cập nhật Biển số & HĐĐT — ${plateModal.code}`} onClose={() => setPlateModal(null)}>
          <form onSubmit={handleSavePlate}>
            <div className="muted" style={{ marginBottom: 10 }}>
              Khách hàng: <strong>{plateModal.buyerName || plateModal.leadName}</strong> · VIN: <strong>{plateModal.vin || '—'}</strong> · LPTB: {fmtMoney(plateModal.registrationFee)}
            </div>
            <Field label="Biển số đăng ký TT79 *">
              <input required value={plateForm.licensePlate} onChange={e => setPlateForm({ ...plateForm, licensePlate: e.target.value })} placeholder="VD: 30K-889.99" />
            </Field>
            <Field label="Số Hóa đơn điện tử TT78">
              <input value={plateForm.einvoiceNo} onChange={e => setPlateForm({ ...plateForm, einvoiceNo: e.target.value })} placeholder="VD: 0000128" />
            </Field>
            <div className="row end" style={{ marginTop: 12 }}>
              <button type="button" className="btn ghost" onClick={() => setPlateModal(null)}>Hủy</button>
              <button type="submit" className="btn">Lưu Biển số &amp; HĐĐT</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}
