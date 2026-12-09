import React, { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, fmtDate, FUNNEL_STAGES, SOURCES, STAGES } from '../api'
import { Badge, ConfirmModal, Field, Flash, Modal, Pagination } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function LeadsPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [stage, setStage] = useState('')
  const [funnelStage, setFunnelStage] = useState('')
  const [q, setQ] = useState('')
  const [models, setModels] = useState([])
  const [provinces, setProvinces] = useState([])
  const [modalLead, setModalLead] = useState(null) // null | {} | lead
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [err, setErr] = useState('')

  const load = async (targetPage = page, targetSize = pageSize) => {
    setErr('')
    try {
      const r = await api.leads(
        stage === '' ? null : Number(stage),
        q,
        targetPage,
        targetSize,
        funnelStage === '' ? null : Number(funnelStage)
      )
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? targetPage)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [stage, funnelStage, page, pageSize, orgVersion])
  useEffect(() => {
    api.models(true).then(r => setModels(r.data || []))
    api.calculatorPresets().then(r => setProvinces(r.data?.provinces || []))
  }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh sách Khách hàng & Phễu Bán hàng Showroom',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} khách hàng${q ? ` · Lọc "${q}"` : ''}`,
      columns: ['Mã KH', 'Họ tên', 'SĐT', 'Địa chỉ', 'Nguồn', 'Xe quan tâm', 'Phễu 7 bước', 'NV Tư vấn', 'Ngày tạo'],
      rows: rows.map(l => [l.code, l.name, l.phone, l.address || '', l.sourceText, l.modelName || '—', l.funnelText || l.stageText, l.salesPerson || '—', fmtDate(l.createdAt)])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-KhachHang-Leads-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-KhachHang-Leads-${today}.pdf` })
    }
  }, [rows, page, totalPages, total, q])

  const handleDelete = async () => {
    if (!deleteTarget) return
    try {
      const res = await api.deleteLead(deleteTarget.id)
      notify(true, res.data.msg)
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
        <h1 style={{ margin: 0 }}>Khách hàng &amp; Phễu Bán hàng</h1>
        <div className="sp" />
        <select style={{ maxWidth: 180 }} value={funnelStage} onChange={e => { setPage(1); setFunnelStage(e.target.value) }}>
          <option value="">Tất cả bước Phễu 7 tầng</option>
          {FUNNEL_STAGES.map(s => <option key={s.id} value={s.id}>{s.name}</option>)}
        </select>
        <select style={{ maxWidth: 155 }} value={stage} onChange={e => { setPage(1); setStage(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          {STAGES.map((s, i) => <option key={i} value={i}>{s}</option>)}
        </select>
        <input style={{ maxWidth: 210 }} placeholder="Tìm tên / SĐT / mã / Sale…" value={q}
          onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}>Tìm</button>
        <button className="btn sm" onClick={() => setModalLead({})}>+ Thêm khách</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Mã KH</th>
              <th>Khách hàng</th>
              <th>SĐT</th>
              <th>Nguồn</th>
              <th>Xe quan tâm</th>
              <th>Phễu 7 bước</th>
              <th>NV Sale</th>
              <th>Ngày tạo</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(l => (
              <tr key={l.id}>
                <td><Link to={`/leads/${l.id}`}><strong>{l.code}</strong></Link></td>
                <td>
                  <Link to={`/leads/${l.id}`}>{l.name}</Link>
                  {l.address && <div className="muted" style={{ fontSize: 11.5 }}>{l.address}</div>}
                </td>
                <td>{l.phone}</td>
                <td>{l.sourceText}</td>
                <td>{l.modelName || '—'}</td>
                <td><Badge text={l.funnelText || l.stageText} css={l.funnelCss || l.stageCss} /></td>
                <td>{l.salesPerson || '—'}</td>
                <td>{fmtDate(l.createdAt)}</td>
                <td className="right">
                  <div className="actions">
                    <Link className="btn ghost xs" to={`/leads/${l.id}`}>Chi tiết</Link>
                    <button className="btn gray xs" onClick={() => setModalLead(l)}>Sửa</button>
                    <button className="btn danger xs" onClick={() => setDeleteTarget(l)}>Xóa</button>
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={9} className="muted" style={{ padding: 20 }}>Không có khách hàng phù hợp.</td></tr>}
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

      {modalLead !== null && (
        <LeadFormModal
          initial={modalLead}
          models={models}
          provinces={provinces}
          onClose={() => setModalLead(null)}
          onSaved={msg => { setModalLead(null); notify(true, msg); load(page, pageSize) }}
        />
      )}

      {deleteTarget && (
        <ConfirmModal
          title="Xác nhận xóa khách hàng"
          message={`Bạn có chắc muốn xóa hồ sơ khách hàng "${deleteTarget.name} (${deleteTarget.code})"?`}
          onCancel={() => setDeleteTarget(null)}
          onConfirm={handleDelete}
        />
      )}
    </>
  )
}

export function LeadFormModal({ initial, models, provinces, onClose, onSaved }) {
  const isEdit = Boolean(initial?.id)
  const [f, setF] = useState({
    name: initial?.name || '',
    phone: initial?.phone || '',
    email: initial?.email || '',
    identityNo: initial?.identityNo || '',
    address: initial?.address || '',
    provinceCode: initial?.provinceCode || 'HN',
    source: initial?.source ?? 0,
    modelId: initial?.modelId || '',
    salesPerson: initial?.salesPerson || '',
    note: initial?.note || ''
  })
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })

  const save = async (e) => {
    e.preventDefault()
    if (!f.name.trim() || !f.phone.trim()) { setErr('Cần họ tên và số điện thoại.'); return }
    try {
      const payload = {
        ...f,
        source: Number(f.source),
        modelId: f.modelId ? Number(f.modelId) : null
      }
      if (isEdit) {
        await api.updateLead(initial.id, payload)
        onSaved('Đã cập nhật hồ sơ khách hàng.')
      } else {
        await api.createLead(payload)
        onSaved('Đã thêm khách hàng mới.')
      }
    } catch (ex) { setErr(ex.message) }
  }

  return (
    <Modal title={isEdit ? `Sửa khách hàng ${initial.code}` : 'Thêm khách hàng mới'} onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <form onSubmit={save}>
        <div className="row">
          <Field label="Họ tên *"><input value={f.name} onChange={e => up('name', e.target.value)} /></Field>
          <Field label="SĐT *"><input value={f.phone} onChange={e => up('phone', e.target.value)} /></Field>
        </div>
        <div className="row">
          <Field label="Email"><input value={f.email} onChange={e => up('email', e.target.value)} /></Field>
          <Field label="CCCD / CMND"><input value={f.identityNo} onChange={e => up('identityNo', e.target.value)} /></Field>
        </div>
        <div className="row">
          <Field label="Địa chỉ"><input value={f.address} onChange={e => up('address', e.target.value)} /></Field>
          <Field label="Tỉnh/TP đăng ký xe">
            <select value={f.provinceCode} onChange={e => up('provinceCode', e.target.value)}>
              {provinces.map(p => <option key={p.code} value={p.code}>{p.name} ({Math.round(p.registrationRate * 100)}% LPTB)</option>)}
            </select>
          </Field>
        </div>
        <div className="row">
          <Field label="Nguồn Lead">
            <select value={f.source} onChange={e => up('source', e.target.value)}>
              {SOURCES.map((s, i) => <option key={i} value={i}>{s}</option>)}
            </select>
          </Field>
          <Field label="Xe quan tâm">
            <select value={f.modelId} onChange={e => up('modelId', e.target.value)}>
              <option value="">— Chưa chọn —</option>
              {models.map(m => <option key={m.id} value={m.id}>{m.name} ({m.code})</option>)}
            </select>
          </Field>
        </div>
        <div className="row">
          <Field label="NV Tư vấn"><input value={f.salesPerson} onChange={e => up('salesPerson', e.target.value)} /></Field>
          <Field label="Ghi chú"><input value={f.note} onChange={e => up('note', e.target.value)} /></Field>
        </div>
        <div style={{ marginTop: 14 }} className="actions">
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm">{isEdit ? 'Lưu thay đổi' : 'Lưu khách hàng'}</button>
        </div>
      </form>
    </Modal>
  )
}
