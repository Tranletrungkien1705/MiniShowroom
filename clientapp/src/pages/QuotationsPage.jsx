import React, { useEffect, useState } from 'react'
import { api, fmtDate, fmtMoney } from '../api'
import { Badge, Field, Flash, Modal, Pagination } from '../components/Common'
import { VinaAvatar, VinaImageUploader } from '../vinacore-ui/components/VinaImageUploader.jsx'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const STATUS_BADGE = {
  Draft: 'secondary', PendingManager: 'warning', PendingDirector: 'danger',
  Approved: 'success', Rejected: 'dark', SentToCustomer: 'info', Accepted: 'primary', Converted: 'success'
}

export default function QuotationsPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')
  const [createOpen, setCreateOpen] = useState(false)
  const [rejectTarget, setRejectTarget] = useState(null)
  const [rejectReason, setRejectReason] = useState('')
  const [leads, setLeads] = useState([])
  const [models, setModels] = useState([])
  const [form, setForm] = useState({ leadId: '', modelId: '', discountAmount: 15000000, accessoriesAmount: 10000000, provinceCode: 'HN', branchCode: 'SR-HN-01', salesPerson: 'Sale Hoa', note: '' })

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
    api.leads(null, '', null).then(r => setLeads(Array.isArray(r.data) ? r.data : (r.data?.items || []))).catch(() => {})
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

  const handleCreate = async (e) => {
    e.preventDefault()
    try {
      const r = await api.createQuotation({
        ...form,
        leadId: Number(form.leadId),
        modelId: Number(form.modelId),
        discountAmount: Number(form.discountAmount) || 0,
        accessoriesAmount: Number(form.accessoriesAmount) || 0
      })
      notify(true, `Đã lập Báo giá ${r.data.quoteNo} (CK ${r.data.discountPct}% · Cấp duyệt: ${r.data.approvalTier})`)
      setCreateOpen(false)
      load(1, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  const doAct = async (fn, msg) => {
    try {
      await fn()
      notify(true, msg)
      load(page, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  const handleReject = async (e) => {
    e.preventDefault()
    try {
      await api.rejectQuotation(rejectTarget.id, rejectReason)
      notify(true, `Đã từ chối báo giá ${rejectTarget.quoteNo}`)
      setRejectTarget(null); setRejectReason('')
      load(page, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  const selModel = models.find(m => m.id === Number(form.modelId))
  const previewDiscPct = selModel?.listPrice > 0 ? ((Number(form.discountAmount) || 0) * 100 / selModel.listPrice).toFixed(2) : 0

  return (
    <>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Báo giá Lăn bánh &amp; Kiểm soát Chiết khấu (&gt;5% / &gt;10%)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>≤5% tự duyệt · &gt;5% trình Trưởng phòng KD · &gt;10% trình Giám đốc Showroom phê duyệt trước khi chốt Deal</div>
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
        <input style={{ maxWidth: 190 }} placeholder="Tìm Số BG, Khách…" value={q} onChange={e => setQ(e.target.value)} />
        <button className="btn ghost sm" onClick={() => load(1, pageSize)}>Tìm</button>
        <button className="btn sm" onClick={() => {
          setForm(f => ({ ...f, leadId: leads[0]?.id || '', modelId: models[0]?.id || '' }))
          setCreateOpen(true)
        }}>+ Lập Báo giá</button>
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
              <tr key={r.id}>
                <td><strong>{r.quoteNo}</strong><div className="muted" style={{ fontSize: 11 }}>{r.branchCode}</div></td>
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
                <td className="right">
                  <div className="actions">
                    {(r.approvalStatus === 'PendingManager' || r.approvalStatus === 'PendingDirector') && (
                      <>
                        <button className="btn xs" onClick={() => doAct(() => api.approveQuotation(r.id, 'Giám đốc Showroom'), `Đã phê duyệt ${r.quoteNo}`)}>Phê duyệt</button>
                        <button className="btn danger xs" onClick={() => setRejectTarget(r)}>Từ chối</button>
                      </>
                    )}
                    {r.approvalStatus === 'Approved' && (
                      <button className="btn ghost xs" onClick={() => doAct(() => api.sendQuotation(r.id), `Đã gửi báo giá ${r.quoteNo}`)}>Gửi KH</button>
                    )}
                    {(r.approvalStatus === 'Approved' || r.approvalStatus === 'SentToCustomer' || r.approvalStatus === 'Accepted') && (
                      <button className="btn teal xs" onClick={() => doAct(() => api.convertQuotationToDeal(r.id), `Đã chốt Deal từ ${r.quoteNo}`)}>Chốt thành Deal</button>
                    )}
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

      {createOpen && (
        <Modal title="Lập Báo giá & Kiểm tra Ngưỡng Chiết khấu" onClose={() => setCreateOpen(false)}>
          <form onSubmit={handleCreate}>
            <Field label="Khách hàng Lead *">
              <select required value={form.leadId} onChange={e => setForm({ ...form, leadId: e.target.value })}>
                <option value="">-- Chọn khách hàng --</option>
                {leads.map(l => <option key={l.id} value={l.id}>{l.code} — {l.name} ({l.phone})</option>)}
              </select>
            </Field>
            <Field label="Mẫu xe *">
              <select required value={form.modelId} onChange={e => setForm({ ...form, modelId: e.target.value })}>
                <option value="">-- Chọn mẫu xe --</option>
                {models.map(m => <option key={m.id} value={m.id}>{m.code} — {m.name} ({fmtMoney(m.listPrice)})</option>)}
              </select>
            </Field>
            {selModel && <div style={{ display: 'flex', alignItems: 'center', gap: 8, margin: '6px 0' }}><VinaAvatar src={selModel.imageUrl} name={selModel.name} size={44} shape="rounded" /><span className="muted">{selModel.variant || selModel.name}</span></div>}
            <div className="row">
              <Field label="Chiết khấu đề xuất (đ)"><input type="number" min={0} value={form.discountAmount} onChange={e => setForm({ ...form, discountAmount: e.target.value })} /></Field>
              <Field label="Gói phụ kiện (đ)"><input type="number" min={0} value={form.accessoriesAmount} onChange={e => setForm({ ...form, accessoriesAmount: e.target.value })} /></Field>
            </div>
            {Number(previewDiscPct) > 5 && (
              <div className="flash err" style={{ marginTop: 10 }}>
                Chiết khấu {previewDiscPct}% vượt ngưỡng 5% — Báo giá sẽ khóa chốt Deal cho tới khi được {Number(previewDiscPct) > 10 ? 'Giám đốc Showroom (>10%)' : 'Trưởng phòng KD (>5%)'} phê duyệt!
              </div>
            )}
            <div className="row">
              <Field label="Tỉnh ĐK"><input value={form.provinceCode} onChange={e => setForm({ ...form, provinceCode: e.target.value })} /></Field>
              <Field label="TVBH"><input value={form.salesPerson} onChange={e => setForm({ ...form, salesPerson: e.target.value })} /></Field>
            </div>
            <Field label="Ghi chú"><input value={form.note} onChange={e => setForm({ ...form, note: e.target.value })} /></Field>
            <div className="actions" style={{ marginTop: 14 }}>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Tạo Báo giá</button>
            </div>
          </form>
        </Modal>
      )}

      {rejectTarget && (
        <Modal title={`Từ chối Báo giá ${rejectTarget.quoteNo}`} onClose={() => setRejectTarget(null)}>
          <form onSubmit={handleReject}>
            <Field label="Lý do từ chối chiết khấu *">
              <textarea required rows={3} value={rejectReason} onChange={e => setRejectReason(e.target.value)} placeholder="VD: Chiết khấu vượt trần biên lợi nhuận tháng..." />
            </Field>
            <div className="actions" style={{ marginTop: 12 }}>
              <button type="button" className="btn gray sm" onClick={() => setRejectTarget(null)}>Hủy</button>
              <button type="submit" className="btn danger sm">Xác nhận Từ chối</button>
            </div>
          </form>
        </Modal>
      )}
    </>
  )
}
