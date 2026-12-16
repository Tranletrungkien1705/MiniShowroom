import React, { useEffect, useState } from 'react'
import { api, fmtDateTime } from '../api'
import { Badge, Flash, Pagination } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function SystemIntegrationsPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [status, setStatus] = useState('')
  const [err, setErr] = useState('')

  const load = async (pg = page, sz = pageSize) => {
    setErr('')
    try {
      const r = await api.outbox({ status, page: pg, pageSize: sz })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? pg)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [status, page, pageSize, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Nhật ký Outbox Tích hợp Hệ sinh thái Fleet',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} sự kiện`,
      columns: ['Mã Event', 'Deal', 'Dịch vụ đích', 'Endpoint', 'Nội dung', 'Trạng thái', 'HTTP / Kết quả', 'Retry', 'Thời gian'],
      rows: rows.map(r => [r.eventNo, r.dealCode, r.targetService, r.endpoint || '—', r.payloadSummary, r.status, r.httpStatus ? `HTTP ${r.httpStatus} · ${r.responseSummary || ''}` : (r.responseSummary || '—'), r.retryCount, fmtDateTime(r.sentAt || r.createdAt)])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-OutboxFleet-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-OutboxFleet-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const retry = async (id) => {
    try {
      const r = await api.retryOutbox(id)
      notify(r.data.status === 'Sent', `Outbox ${r.data.eventNo}: ${r.data.status} (${r.data.responseSummary || ''})`)
      load(page, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Outbox Tích hợp Hệ sinh thái Fleet (5 App Connectors)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Theo dõi trạng thái đồng bộ QinvoiceLite TT78, MiniInsurance, MiniStamp, MiniLoyalty &amp; MiniNotify + Retry thủ công</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 165 }} value={status} onChange={e => { setPage(1); setStatus(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          <option value="Sent">Đã gửi (Thành công)</option>
          <option value="Failed">Thất bại (Lỗi / Cần thử lại)</option>
          <option value="Pending">Chờ xử lý</option>
        </select>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Mã Event</th>
              <th>Deal</th>
              <th>Dịch vụ đích</th>
              <th>Nội dung</th>
              <th>Trạng thái</th>
              <th>HTTP / Kết quả</th>
              <th>Retry</th>
              <th>Thời gian</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(r => (
              <tr key={r.id}>
                <td><strong>{r.eventNo}</strong></td>
                <td><span className="pill">{r.dealCode}</span></td>
                <td><strong>{r.targetService}</strong><div className="muted" style={{ fontSize: 11 }}>{r.endpoint}</div></td>
                <td>{r.payloadSummary}</td>
                <td><Badge text={r.status} css={r.status === 'Sent' ? 'success' : r.status === 'Failed' ? 'danger' : 'warning'} /></td>
                <td>{r.httpStatus ? `HTTP ${r.httpStatus} · ` : ''}{r.responseSummary || '—'}</td>
                <td>{r.retryCount}</td>
                <td>{fmtDateTime(r.sentAt || r.createdAt)}</td>
                <td className="right">
                  {r.status !== 'Sent' && <button className="btn warn xs" onClick={() => retry(r.id)}>Retry Gửi lại</button>}
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={9} className="muted" style={{ padding: 20 }}>Chưa có sự kiện tích hợp.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination page={page} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p => setPage(p)} onPageSizeChange={sz => { setPage(1); setPageSize(sz) }} />
    </>
  )
}
