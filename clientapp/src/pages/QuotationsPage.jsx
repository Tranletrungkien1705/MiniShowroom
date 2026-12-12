import React, { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtDate, fmtMoney } from '../api'
import { Badge, Flash, Pagination } from '../components/Common'
import { VinaAvatar } from '../vinacore-ui/components/VinaImageUploader.jsx'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const STATUS_BADGE = {
  Draft: 'secondary', PendingManager: 'warning', PendingDirector: 'danger',
  Approved: 'success', Rejected: 'dark', SentToCustomer: 'info', Accepted: 'primary', Converted: 'success'
}

export default function QuotationsPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')
  const [models, setModels] = useState([])

  const load = async (pg = page, sz = pageSize) => {
    setErr('')
    try {
      const r = await api.quotations({ status, q, page: pg, pageSize: sz })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? pg)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [status, page, pageSize, orgVersion])
  useEffect(() => {
    api.models(true).then(r => setModels(r.data || [])).catch(() => {})
  }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh sách Báo giá Lăn bánh & Kiểm soát Chiết khấu',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} báo giá`,
      columns: ['Số Báo giá', 'Khách hàng', 'SĐT', 'Mẫu xe', 'Giá xe', 'Chiết khấu', 'Tổng lăn bánh', 'Cấp duyệt', 'Trạng thái', 'Hiệu lực'],
      rows: rows.map(r => [r.quoteNo, r.customerName, r.customerPhone, r.modelName, r.vehicleListPrice, `${r.discountPct}% (${fmtMoney(r.discountAmount)})`, r.rollingEstimateTotal, r.approvalTier, r.approvalStatus, fmtDate(r.validUntil)])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BaoGiaLanBanh-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BaoGiaLanBanh-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const doAct = async (e, fn, msg) => {
    e.stopPropagation()
    try {
      const res = await fn()
      notify(true, msg)
      if (res?.data?.dealId) {
        navigate(`/deals/${res.data.dealId}`)
        return
      }
      load(page, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Báo giá Lăn bánh &amp; Kiểm soát Chiết khấu (&gt;5% / &gt;10%)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>≤5% tự duyệt · &gt;5% trình Trưởng phòng KD · &gt;10% trình Giám đốc Showroom | Bấm vào dòng để mở không gian chi tiết 4 tab</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 175 }} value={status} onChange={e => { setPage(1); setStatus(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          <option value="PendingManager">PendingManager (&gt;5%)</option>
          <option value="PendingDirector">PendingDirector (&gt;10%)</option>
          <option value="Approved">Approved (Đã duyệt)</option>
          <option value="SentToCustomer">SentToCustomer</option>
          <option value="Converted">Converted (Đã chốt Deal)</option>
          <option value="Rejected">Rejected</option>
        </select>
        <input style={{ maxWidth: 190 }} placeholder="Tìm Số BG, Khách…" value={q} onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => load(1, pageSize)}>Tìm</button>
        <button className="btn sm" onClick={() => navigate('/quotations/new')}>+ Lập Báo giá</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Số Báo giá</th>
              <th>Khách hàng</th>
              <th>Mẫu xe</th>
              <th className="right">Giá xe</th>
              <th className="right">Chiết khấu</th>
              <th className="right">Tổng lăn bánh</th>
              <th>Cấp duyệt</th>
              <th>Trạng thái</th>
              <th>Hiệu lực</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(r => (
              <tr key={r.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/quotations/${r.id}`)}>
                <td>
                  <Link to={`/quotations/${r.id}`} onClick={e => e.stopPropagation()}><strong>{r.quoteNo}</strong></Link>
                  <div className="muted" style={{ fontSize: 11 }}>{r.branchCode}</div>
                </td>
                <td><strong>{r.customerName}</strong><div className="muted" style={{ fontSize: 11 }}>{r.customerPhone}</div></td>
                <td>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                    <VinaAvatar src={models.find(m => m.name === r.modelName)?.imageUrl} name={r.modelName} size={44} shape="rounded" />
                    {r.modelName}
                  </div>
                </td>
                <td className="right">{fmtMoney(r.vehicleListPrice)}</td>
                <td className="right"><Badge text={`${r.discountPct}% (${fmtMoney(r.discountAmount)})`} css={r.discountPct > 10 ? 'danger' : r.discountPct > 5 ? 'warning' : 'secondary'} /></td>
                <td className="right"><strong>{fmtMoney(r.rollingEstimateTotal)}</strong></td>
                <td><span className="pill">{r.approvalTier}</span></td>
                <td><Badge text={r.approvalStatus} css={STATUS_BADGE[r.approvalStatus] || 'secondary'} /></td>
                <td>{fmtDate(r.validUntil)}</td>
                <td className="right" onClick={e => e.stopPropagation()}>
                  <div className="actions">
                    {(r.approvalStatus === 'PendingManager' || r.approvalStatus === 'PendingDirector') && (
                      <button className="btn xs" onClick={e => doAct(e, () => api.approveQuotation(r.id, 'Giám đốc Showroom'), `Đã phê duyệt ${r.quoteNo}`)}>Duyệt</button>
                    )}
                    {(r.approvalStatus === 'Approved' || r.approvalStatus === 'SentToCustomer' || r.approvalStatus === 'Accepted') && (
                      <button className="btn teal xs" onClick={e => doAct(e, () => api.convertQuotationToDeal(r.id), `Đã chốt Deal từ ${r.quoteNo}`)}>Chốt Deal</button>
                    )}
                    <Link className="btn ghost xs" to={`/quotations/${r.id}`}>Chi tiết →</Link>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={10} className="muted" style={{ padding: 20 }}>Chưa có báo giá nào.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination page={page} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p => setPage(p)} onPageSizeChange={sz => { setPage(1); setPageSize(sz) }} />
    </div>
  )
}
