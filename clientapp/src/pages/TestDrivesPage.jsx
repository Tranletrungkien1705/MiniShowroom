import React, { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, fmtDateTime, TD_STATUSES } from '../api'
import { Badge, ConfirmModal, Flash, Pagination } from '../components/Common'
import { TestDriveFormModal } from './LeadDetailPage'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function TestDrivesPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [modelId, setModelId] = useState('')
  const [q, setQ] = useState('')
  const [models, setModels] = useState([])
  const [leads, setLeads] = useState([])
  const [modalTd, setModalTd] = useState(null)
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [err, setErr] = useState('')

  const load = async (targetPage = page, targetSize = pageSize) => {
    setErr('')
    try {
      const r = await api.testDrives({
        status: status === '' ? undefined : Number(status),
        modelId: modelId === '' ? undefined : Number(modelId),
        q,
        page: targetPage,
        pageSize: targetSize
      })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? targetPage)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [status, modelId, page, pageSize, orgVersion])
  useEffect(() => {
    api.models(true).then(r => setModels(r.data || []))
    api.leads(null, '', null).then(r => setLeads(Array.isArray(r.data) ? r.data : (r.data?.items || [])))
  }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh sách Lịch Lái thử Toàn Showroom',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} lịch hẹn`,
      columns: ['Mã KH', 'Khách hàng', 'SĐT', 'Mẫu xe', 'Thời gian hẹn', 'GPLX', 'NV Phụ trách', 'Trạng thái'],
      rows: rows.map(t => [t.leadCode, t.leadName, t.leadPhone, t.modelName, fmtDateTime(t.scheduledAt), t.driverLicenseNo || '—', t.salesPerson || '—', t.statusText])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-LichLaiThu-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-LichLaiThu-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const setTdStatus = async (id, st) => {
    try {
      await api.setTdStatus(id, st)
      notify(true, 'Đã cập nhật trạng thái lịch lái thử.')
      load(page, pageSize)
    } catch (e) { notify(false, e.message) }
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    try {
      await api.deleteTestDrive(deleteTarget.id)
      notify(true, 'Đã xóa lịch lái thử.')
      setDeleteTarget(null)
      load(page, pageSize)
    } catch (e) {
      notify(false, e.message)
      setDeleteTarget(null)
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Lịch Lái thử Toàn Showroom</h1>
        <div className="sp" />
        <select style={{ maxWidth: 165 }} value={status} onChange={e => { setPage(1); setStatus(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          {TD_STATUSES.map((s, i) => <option key={i} value={i}>{s}</option>)}
        </select>
        <select style={{ maxWidth: 175 }} value={modelId} onChange={e => { setPage(1); setModelId(e.target.value) }}>
          <option value="">Tất cả mẫu xe</option>
          {models.map(m => <option key={m.id} value={m.id}>{m.name}</option>)}
        </select>
        <input style={{ maxWidth: 200 }} placeholder="Tìm khách / SĐT / xe…" value={q}
          onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}>Tìm</button>
        <button className="btn sm" onClick={() => setModalTd({})}>+ Đặt lịch lái thử</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Khách hàng</th>
              <th>Mẫu xe</th>
              <th>Thời gian hẹn</th>
              <th>GPLX / ODO</th>
              <th>NV Phụ trách</th>
              <th>Trạng thái</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(t => (
              <tr key={t.id}>
                <td>
                  <Link to={`/leads/${t.leadId}`}><strong>{t.leadName}</strong></Link>
                  <div className="muted" style={{ fontSize: 11.5 }}>{t.leadCode} · {t.leadPhone}</div>
                </td>
                <td>{t.modelName}</td>
                <td>{fmtDateTime(t.scheduledAt)}</td>
                <td>
                  <div>{t.driverLicenseNo || '—'}</div>
                  {(t.odoStart != null || t.odoEnd != null) && (
                    <div className="muted" style={{ fontSize: 11.5 }}>ODO: {t.odoStart ?? '—'} → {t.odoEnd ?? '—'} km</div>
                  )}
                </td>
                <td>{t.salesPerson || '—'}</td>
                <td><Badge text={t.statusText} css={t.statusCss} /></td>
                <td className="right">
                  <div className="actions">
                    {t.status === 0 && (
                      <>
                        <button className="btn teal xs" onClick={() => setTdStatus(t.id, 1)}>Hoàn thành</button>
                        <button className="btn warn xs" onClick={() => setTdStatus(t.id, 2)}>Không đến</button>
                        <button className="btn gray xs" onClick={() => setTdStatus(t.id, 3)}>Hủy</button>
                      </>
                    )}
                    <button className="btn gray xs" onClick={() => setModalTd(t)}>Sửa</button>
                    <button className="btn danger xs" onClick={() => setDeleteTarget(t)}>Xóa</button>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={7} className="muted" style={{ padding: 20 }}>Chưa có lịch lái thử.</td></tr>}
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

      {modalTd !== null && (
        <TestDriveFormModal
          initial={modalTd}
          models={models}
          leads={leads}
          onClose={() => setModalTd(null)}
          onSaved={msg => { setModalTd(null); notify(true, msg); load(page, pageSize) }}
        />
      )}

      {deleteTarget && (
        <ConfirmModal
          title="Xác nhận xóa lịch lái thử"
          message={`Xóa lịch lái thử của "${deleteTarget.leadName}" với xe "${deleteTarget.modelName}"?`}
          onCancel={() => setDeleteTarget(null)}
          onConfirm={handleDelete}
        />
      )}
    </>
  )
}
