import React, { useEffect, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { api, DEAL_STATUSES, fmtMoney } from '../api'
import { Badge, ConfirmModal, Flash, Pagination } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function DealsPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [err, setErr] = useState('')

  useEffect(() => {
    const openParam = searchParams.get('open') || new URLSearchParams(window.location.hash.split('?')[1] || '').get('open')
    if (openParam) {
      navigate(`/deals/${openParam}`, { replace: true })
    }
  }, [searchParams, navigate])

  const load = async (targetPage = page, targetSize = pageSize) => {
    setErr('')
    try {
      const r = await api.deals(status === '' ? null : Number(status), q, targetPage, targetSize)
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? targetPage)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [status, page, pageSize, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh sách Thương vụ & Hợp đồng Bán xe (Deals)',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} thương vụ`,
      columns: ['Mã Deal', 'Khách hàng', 'Mẫu xe', 'Tổng lăn bánh', 'Còn phải thu', 'Số VIN', 'Trạng thái'],
      rows: rows.map(d => [d.code, d.buyerName || d.leadName, d.modelName, d.totalPayable, d.remaining, d.vin || '—', d.statusText])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-ThuongVu-Deals-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-ThuongVu-Deals-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const printDeal = async (e, d) => {
    e.stopPropagation()
    try { await api.exportDealProposalPdf(d.id, d.code) }
    catch (ex) { notify(false, ex.message) }
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    try {
      const res = await api.deleteDeal(deleteTarget.id)
      notify(true, res.data.msg)
      setDeleteTarget(null)
      load(page, pageSize)
    } catch (e) {
      notify(false, e.message)
      setDeleteTarget(null)
    }
  }

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Thương vụ &amp; Hợp đồng Bán xe</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Bấm vào thương vụ để mở không gian chi tiết 5 tab (Lăn bánh · Phụ kiện · Thanh toán/Vay · VIN/Biển số · PDI)</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 165 }} value={status} onChange={e => { setPage(1); setStatus(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          {DEAL_STATUSES.map((s, i) => <option key={i} value={i}>{s}</option>)}
        </select>
        <input style={{ maxWidth: 210 }} placeholder="Tìm mã Deal / khách / VIN…" value={q}
          onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}>Tìm</button>
        <button className="btn sm" onClick={() => navigate('/deals/new')}>+ Tạo Thương vụ</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Mã Deal</th>
              <th>Khách hàng</th>
              <th>Mẫu xe</th>
              <th className="right">Tổng lăn bánh</th>
              <th className="right">Còn lại</th>
              <th>VIN</th>
              <th>Trạng thái</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(d => (
              <tr key={d.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/deals/${d.id}`)}>
                <td>
                  <Link to={`/deals/${d.id}`} onClick={e => e.stopPropagation()}><strong>{d.code}</strong></Link>
                </td>
                <td>{d.buyerName || d.leadName}</td>
                <td>{d.modelName}</td>
                <td className="right"><strong>{fmtMoney(d.totalPayable)}</strong></td>
                <td className="right">{fmtMoney(d.remaining)}</td>
                <td>{d.vin || '—'}</td>
                <td><Badge text={d.statusText} css={d.statusCss} /></td>
                <td className="right" onClick={e => e.stopPropagation()}>
                  <div className="actions">
                    <Link className="btn xs" to={`/deals/${d.id}`}>Chi tiết →</Link>
                    <button className="btn teal xs" onClick={e => printDeal(e, d)}>In Phiếu (.pdf)</button>
                    <Link className="btn ghost xs" to={`/handover/${d.id}`}>PDI Giao xe</Link>
                    {d.status !== 2 && <button className="btn danger xs" onClick={() => setDeleteTarget(d)}>Xóa</button>}
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={8} className="muted" style={{ padding: 20 }}>Chưa có thương vụ nào.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination
        page={page}
        pageSize={pageSize}
        total={total}
        totalPages={totalPages}
        onPageChange={p => setPage(p)}
        onPageSizeChange={sz => { setPage(1); setPageSize(sz) }}
      />

      {deleteTarget && (
        <ConfirmModal
          title="Xác nhận xóa thương vụ"
          message={`Xóa thương vụ ${deleteTarget.code} của khách hàng ${deleteTarget.buyerName || deleteTarget.leadName}?`}
          onCancel={() => setDeleteTarget(null)}
          onConfirm={handleDelete}
        />
      )}
    </div>
  )
}
