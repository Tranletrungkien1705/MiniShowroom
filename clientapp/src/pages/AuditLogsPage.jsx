import React, { useEffect, useState } from 'react'
import { api, fmtDateTime } from '../api'
import { Badge, Flash, Pagination } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function AuditLogsPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(25)
  const [entityType, setEntityType] = useState('')
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')

  const load = async (pg = page, sz = pageSize) => {
    setErr('')
    try {
      const r = await api.auditLogs({ entityType, q, page: pg, pageSize: sz })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? pg)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [entityType, page, pageSize, orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Nhật ký Kiểm toán & Chuyển trạng thái Showroom',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} bản ghi`,
      columns: ['Thời gian', 'Đối tượng', 'Mã chứng từ', 'Hành động', 'Từ trạng thái', 'Sang trạng thái', 'Người thực hiện', 'Chi tiết nghiệp vụ'],
      rows: rows.map(r => [fmtDateTime(r.createdAt), r.entityType, r.entityCode, r.action, r.fromState || '—', r.toState || '—', r.actor, r.detail || '—'])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-NhatKyKiemToan-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-NhatKyKiemToan-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Nhật ký Kiểm toán &amp; Chuyển trạng thái (Audit Trail)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Lưu vết phê duyệt chiết khấu, đổi VIN, xác nhận phiếu thu, giải ngân ngân hàng &amp; hoàn tất bàn giao PDI</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 180 }} value={entityType} onChange={e => { setPage(1); setEntityType(e.target.value) }}>
          <option value="">Tất cả đối tượng</option>
          <option value="ShowroomQuotation">ShowroomQuotation</option>
          <option value="Deal">Deal</option>
          <option value="PaymentReceipt">PaymentReceipt</option>
          <option value="LoanApplication">LoanApplication</option>
          <option value="IntegrationOutbox">IntegrationOutbox</option>
        </select>
        <input style={{ maxWidth: 200 }} placeholder="Tìm mã chứng từ, chi tiết…" value={q} onChange={e => setQ(e.target.value)} />
        <button className="btn ghost sm" onClick={() => load(1, pageSize)}>Tìm</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Thời gian</th>
              <th>Đối tượng</th>
              <th>Mã chứng từ</th>
              <th>Hành động</th>
              <th>Từ → Sang</th>
              <th>Người thực hiện</th>
              <th>Chi tiết nghiệp vụ</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(r => (
              <tr key={r.id}>
                <td className="muted">{fmtDateTime(r.createdAt)}</td>
                <td><Badge text={r.entityType} css="primary" /></td>
                <td><span className="pill">{r.entityCode}</span></td>
                <td><strong>{r.action}</strong></td>
                <td>{r.fromState || '—'} → <strong>{r.toState || '—'}</strong></td>
                <td>{r.actor}</td>
                <td className="muted">{r.detail}</td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={7} className="muted" style={{ padding: 20 }}>Chưa có bản ghi kiểm toán.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination page={page} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p => setPage(p)} onPageSizeChange={sz => { setPage(1); setPageSize(sz) }} />
    </>
  )
}
