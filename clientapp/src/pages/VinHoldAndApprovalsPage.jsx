import React, { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtDate, fmtMoney } from '../api'
import { Badge, Field, Flash, Modal } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function VinHoldAndApprovalsPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [tab, setTab] = useState('vin-hold')
  const [vehicles, setVehicles] = useState([])
  const [deals, setDeals] = useState([])
  const [quotes, setQuotes] = useState([])
  const [loading, setLoading] = useState(true)
  const [err, setErr] = useState('')

  const [holdTarget, setHoldTarget] = useState(null)
  const [holdDealId, setHoldDealId] = useState('')
  const [holdNote, setHoldNote] = useState('')
  const [rejectTarget, setRejectTarget] = useState(null)
  const [rejectReason, setRejectReason] = useState('')

  const loadAll = async () => {
    setLoading(true); setErr('')
    try {
      const [vRes, dRes, qRes] = await Promise.all([
        api.mastersList('vehicles', { page: 1, pageSize: 100 }),
        api.deals(null, '', 1, 100),
        api.quotations({ page: 1, pageSize: 100 })
      ])
      setVehicles(vRes.data?.items || [])
      setDeals((dRes.data?.items || []).filter(d => d.status !== 2 && d.status !== 3))
      setQuotes((qRes.data?.items || []).filter(q =>
        q.approvalStatus === 'PendingManager' || q.approvalStatus === 'PendingDirector' || (q.approvalStatus === 'Draft' && q.discountPct > 5)
      ))
    } catch (e) { setErr(e.message) }
    finally { setLoading(false) }
  }

  useEffect(() => { loadAll() }, [orgVersion])

  const reservedList = vehicles.filter(v => v.status === 'Reserved')
  const availableList = vehicles.filter(v => v.status === 'InStock' || v.status === 'ReadyForDelivery')

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (tab === 'approvals') {
      const payload = {
        title: 'Danh sách Báo giá chờ Duyệt Giảm giá Showroom',
        subtitle: `${quotes.length} báo giá vượt ngưỡng TVBH cần phê duyệt`,
        columns: ['Số Báo giá', 'Khách hàng', 'SĐT', 'Mẫu xe', 'Giá niêm yết', 'Chiết khấu', 'Tổng lăn bánh', 'Cấp duyệt', 'Trạng thái'],
        rows: quotes.map(q => [q.quoteNo, q.customerName, q.customerPhone, q.modelName, q.vehicleListPrice, `${q.discountPct}% (${fmtMoney(q.discountAmount)})`, q.rollingEstimateTotal, q.approvalTier, q.approvalStatus])
      }
      return {
        title: payload.title,
        onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-DuyetGiamGia-${today}.xlsx` }),
        onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-DuyetGiamGia-${today}.pdf` })
      }
    }
    const vinRows = vehicles.filter(v => v.status !== 'Delivered')
    const payload = {
      title: 'Danh sách Giữ chỗ Số khung VIN 48h Showroom',
      subtitle: `${reservedList.length} VIN đang giữ chỗ · ${availableList.length} VIN sẵn sàng giữ`,
      columns: ['Số khung VIN', 'Mẫu xe', 'Màu', 'Chi nhánh', 'Khu bãi', 'Ngày về bãi', 'Trạng thái', 'Deal giữ chỗ'],
      rows: vinRows.map(v => [v.vin, v.modelName, v.exteriorColor, v.branchCode, v.warehouseZone, fmtDate(v.arrivalDate), v.status, v.reservedDealCode || '—'])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-GiuChoVIN48h-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-GiuChoVIN48h-${today}.pdf` })
    }
  }, [tab, vehicles, quotes])

  const handleHoldSubmit = async (e) => {
    e.preventDefault()
    if (!holdTarget) return
    try {
      const res = await api.reserveVin48h(holdTarget.id, {
        dealId: holdDealId ? Number(holdDealId) : null,
        note: holdNote || 'Giữ chỗ VIN 48h cho khách chốt cọc',
        actor: 'Giám đốc SR'
      })
      notify(true, res.data.msg)
      setHoldTarget(null); setHoldDealId(''); setHoldNote('')
      loadAll()
    } catch (ex) { notify(false, ex.message) }
  }

  const handleRelease = async (v) => {
    try {
      const res = await api.releaseVinHold(v.id, 'Giám đốc SR')
      notify(true, res.data.msg)
      loadAll()
    } catch (ex) { notify(false, ex.message) }
  }

  const handleApproveQuote = async (q) => {
    try {
      await api.approveQuotation(q.id, 'Giám đốc SR')
      notify(true, `Đã phê duyệt giảm giá ${q.discountPct}% cho báo giá ${q.quoteNo}`)
      loadAll()
    } catch (ex) { notify(false, ex.message) }
  }

  const handleRejectQuote = async (e) => {
    e.preventDefault()
    if (!rejectTarget) return
    try {
      await api.rejectQuotation(rejectTarget.id, rejectReason)
      notify(true, `Đã từ chối báo giá ${rejectTarget.quoteNo}`)
      setRejectTarget(null); setRejectReason('')
      loadAll()
    } catch (ex) { notify(false, ex.message) }
  }

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>B3 · Giữ chỗ VIN 48h &amp; Duyệt Giảm giá Showroom (Giám đốc SR)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>
            Bấm vào số VIN để mở không gian chi tiết (Đồng hồ đếm ngược 48h · Biên lợi nhuận · Chuỗi duyệt chiết khấu)
          </div>
        </div>
        <div className="sp" />
        <button className="btn ghost sm" onClick={loadAll}>Làm mới</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid kpis" style={{ marginBottom: 14 }}>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => setTab('vin-hold')}>
          <div className="v" style={{ color: 'var(--warning)' }}>{reservedList.length}</div>
          <div className="l">VIN đang Giữ chỗ 48h</div>
        </div>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => setTab('vin-hold')}>
          <div className="v" style={{ color: 'var(--success)' }}>{availableList.length}</div>
          <div className="l">VIN Sẵn sàng giữ chỗ (InStock)</div>
        </div>
        <div className="kpi" style={{ cursor: 'pointer' }} onClick={() => setTab('approvals')}>
          <div className="v" style={{ color: quotes.length > 0 ? 'var(--danger)' : 'var(--success)' }}>{quotes.length}</div>
          <div className="l">Báo giá chờ Duyệt Giảm giá</div>
        </div>
      </div>

      <div className="tab-strip">
        <button type="button" className={`tab-btn ${tab === 'vin-hold' ? 'active' : ''}`} onClick={() => setTab('vin-hold')}>
          1. Giữ chỗ VIN 48h ({reservedList.length} đang giữ / {availableList.length} sẵn sàng)
        </button>
        <button type="button" className={`tab-btn ${tab === 'approvals' ? 'active' : ''}`} onClick={() => setTab('approvals')}>
          2. Duyệt Giảm giá Showroom ({quotes.length})
        </button>
      </div>

      {loading && <p className="muted">Đang tải dữ liệu giữ chỗ VIN &amp; duyệt giảm giá…</p>}

      {!loading && tab === 'vin-hold' && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số khung VIN</th>
                <th>Mẫu xe / Màu</th>
                <th>Chi nhánh / Bãi</th>
                <th>Ngày về bãi</th>
                <th>Trạng thái</th>
                <th>Deal / Ghi chú giữ chỗ 48h</th>
                <th className="right">Thao tác</th>
              </tr>
            </thead>
            <tbody>
              {vehicles.filter(v => v.status !== 'Delivered').map(v => (
                <tr key={v.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/vin-hold/${v.id}`)}>
                  <td>
                    <Link to={`/vin-hold/${v.id}`} onClick={e => e.stopPropagation()}><strong>{v.vin}</strong></Link>
                    <div className="muted" style={{ fontSize: 11 }}>Máy: {v.engineNo || '—'}</div>
                  </td>
                  <td><strong>{v.modelName}</strong><div className="muted" style={{ fontSize: 11 }}>{v.modelCode} · {v.exteriorColor}</div></td>
                  <td>{v.branchCode} · <span className="muted">{v.warehouseZone}</span></td>
                  <td>{fmtDate(v.arrivalDate)}</td>
                  <td>
                    <Badge text={v.status} css={v.status === 'Reserved' ? 'warning' : v.status === 'InStock' ? 'success' : 'info'} />
                  </td>
                  <td>
                    <div>{v.reservedDealCode ? <span className="pill">{v.reservedDealCode}</span> : '—'}</div>
                    <div className="muted" style={{ fontSize: 11.5 }}>{v.note || ''}</div>
                  </td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="actions">
                      <Link className="btn xs" to={`/vin-hold/${v.id}`}>Chi tiết →</Link>
                      {v.status === 'Reserved' ? (
                        <button type="button" className="btn xs danger" onClick={() => handleRelease(v)}>Nhả giữ chỗ</button>
                      ) : (v.status === 'InStock' || v.status === 'ReadyForDelivery') ? (
                        <button type="button" className="btn xs ghost" onClick={() => { setHoldTarget(v); setHoldDealId(deals[0]?.id ? String(deals[0].id) : ''); setHoldNote('') }}>
                          Giữ chỗ 48h
                        </button>
                      ) : null}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {!loading && tab === 'approvals' && (
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Số Báo giá</th>
                <th>Khách hàng</th>
                <th>Mẫu xe</th>
                <th className="right">Giá niêm yết</th>
                <th className="right">Chiết khấu</th>
                <th className="right">Tổng lăn bánh</th>
                <th>Cấp duyệt</th>
                <th>Trạng thái</th>
                <th className="right">Phê duyệt</th>
              </tr>
            </thead>
            <tbody>
              {quotes.length === 0 && <tr><td colSpan={9} className="muted" style={{ padding: 20 }}>Không có báo giá nào đang chờ phê duyệt giảm giá.</td></tr>}
              {quotes.map(q => (
                <tr key={q.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/quotations/${q.id}`)}>
                  <td>
                    <Link to={`/quotations/${q.id}`} onClick={e => e.stopPropagation()}><strong>{q.quoteNo}</strong></Link>
                    <div className="muted" style={{ fontSize: 11 }}>{q.salesPerson || 'TVBH'}</div>
                  </td>
                  <td><strong>{q.customerName}</strong><div className="muted" style={{ fontSize: 11 }}>{q.customerPhone}</div></td>
                  <td>{q.modelName}</td>
                  <td className="right">{fmtMoney(q.vehicleListPrice)}</td>
                  <td className="right"><Badge text={`${q.discountPct}% (${fmtMoney(q.discountAmount)})`} css="danger" /></td>
                  <td className="right"><strong>{fmtMoney(q.rollingEstimateTotal)}</strong></td>
                  <td><Badge text={q.approvalTier} css="warning" /></td>
                  <td><Badge text={q.approvalStatus} css="warning" /></td>
                  <td className="right" onClick={e => e.stopPropagation()}>
                    <div className="actions">
                      <Link className="btn xs" to={`/quotations/${q.id}`}>Chi tiết →</Link>
                      <button type="button" className="btn xs teal" onClick={() => handleApproveQuote(q)}>Duyệt giảm giá</button>
                      <button type="button" className="btn xs danger" onClick={() => setRejectTarget(q)}>Từ chối</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {holdTarget && (
        <Modal title={`Giữ chỗ VIN 48h — ${holdTarget.vin}`} onClose={() => setHoldTarget(null)}>
          <form onSubmit={handleHoldSubmit}>
            <div className="muted" style={{ marginBottom: 10 }}>
              Xe: <strong>{holdTarget.modelName}</strong> ({holdTarget.exteriorColor}) · Bãi: {holdTarget.warehouseZone}
            </div>
            <Field label="Gắn với Thương vụ (Deal) (tùy chọn)">
              <select value={holdDealId} onChange={e => setHoldDealId(e.target.value)}>
                <option value="">-- Giữ chỗ theo ghi chú khách hàng --</option>
                {deals.map(d => (
                  <option key={d.id} value={d.id}>{d.code} — {d.buyerName || d.leadName} ({d.modelName})</option>
                ))}
              </select>
            </Field>
            <Field label="Ghi chú giữ chỗ 48h">
              <input value={holdNote} onChange={e => setHoldNote(e.target.value)} placeholder="VD: Khách anh Nam hẹn đóng cọc 50tr trong 48h" />
            </Field>
            <div className="row end" style={{ marginTop: 12 }}>
              <button type="button" className="btn ghost" onClick={() => setHoldTarget(null)}>Hủy</button>
              <button type="submit" className="btn">Xác nhận Giữ chỗ 48h</button>
            </div>
          </form>
        </Modal>
      )}

      {rejectTarget && (
        <Modal title={`Từ chối Báo giá ${rejectTarget.quoteNo}`} onClose={() => setRejectTarget(null)}>
          <form onSubmit={handleRejectQuote}>
            <Field label="Lý do từ chối *">
              <textarea required rows={3} value={rejectReason} onChange={e => setRejectReason(e.target.value)} placeholder="Nhập lý do vượt khung giảm giá..." />
            </Field>
            <div className="row end" style={{ marginTop: 12 }}>
              <button type="button" className="btn ghost" onClick={() => setRejectTarget(null)}>Đóng</button>
              <button type="submit" className="btn danger">Xác nhận Từ chối</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}
