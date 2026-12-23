import React, { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash, Modal, Pagination } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const LOAN_CSS = {
  CollectingDocs: 'secondary', Submitted: 'info', Appraised: 'primary',
  GuaranteeIssued: 'warning', MortgageRegistered: 'info', Disbursed: 'success', Rejected: 'danger'
}

export default function LoansPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')
  const [createOpen, setCreateOpen] = useState(false)
  const [actModal, setActModal] = useState(null)
  const [deals, setDeals] = useState([])
  const [form, setForm] = useState({ dealId: '', bankCode: 'TCB', loanAmount: 650000000, termMonths: 60, interestRatePct: 7.9, note: '' })

  const load = async (pg = page, sz = pageSize) => {
    setErr('')
    try {
      const r = await api.loans({ status, q, page: pg, pageSize: sz })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? pg)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [status, page, pageSize, orgVersion])
  useEffect(() => {
    api.deals(null, '', null).then(r => setDeals(Array.isArray(r.data) ? r.data : (r.data?.items || []))).catch(() => {})
  }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Danh sách Hồ sơ Tín dụng & Giải ngân Ngân hàng',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} hồ sơ vay`,
      columns: ['Mã Hồ sơ', 'Deal', 'Khách hàng', 'Ngân hàng', 'Số tiền vay', 'LTV %', 'Kỳ hạn', 'Lãi suất %', 'Số Bảo lãnh', 'Trạng thái'],
      rows: rows.map(r => [r.loanNo, r.dealCode, r.customerName, r.bankName, r.loanAmount, `${r.ltvPct}%`, `${r.termMonths}T`, `${r.interestRatePct}%`, r.guaranteeNo || '—', r.status])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-HoSoVayNH-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-HoSoVayNH-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const handleCreate = async (e) => {
    e.preventDefault()
    try {
      const r = await api.createLoan({
        dealId: Number(form.dealId), bankCode: form.bankCode, loanAmount: Number(form.loanAmount) || 0,
        termMonths: Number(form.termMonths) || 60, interestRatePct: form.interestRatePct === '' ? null : Number(form.interestRatePct), note: form.note
      })
      notify(true, `Đã nộp hồ sơ vay ${r.data.loanNo}`)
      setCreateOpen(false)
      load(1, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  const handleTransition = async (e) => {
    e.preventDefault()
    try {
      await api.transitionLoan(actModal.id, actModal)
      notify(true, `Đã cập nhật hồ sơ vay -> ${actModal.status}`)
      setActModal(null)
      load(page, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Hồ sơ Tín dụng &amp; Bảo lãnh Ngân hàng (Bank Loan Workflow)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Bấm vào hồ sơ vay để mở trang chi tiết (Lịch trả góp dự kiến · Thẩm định · Cấp Bảo lãnh · Giải ngân)</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 175 }} value={status} onChange={e => { setPage(1); setStatus(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          <option value="Submitted">Submitted (Đã nộp)</option>
          <option value="Appraised">Appraised (Thẩm định)</option>
          <option value="GuaranteeIssued">GuaranteeIssued (Có BL)</option>
          <option value="Disbursed">Disbursed (Đã giải ngân)</option>
          <option value="Rejected">Rejected (Từ chối)</option>
        </select>
        <input style={{ maxWidth: 185 }} placeholder="Tìm Mã HS, Deal, KH…" value={q} onChange={e => setQ(e.target.value)} />
        <button className="btn ghost sm" onClick={() => load(1, pageSize)}>Tìm</button>
        <button className="btn sm" onClick={() => { setForm(f => ({ ...f, dealId: deals[0]?.id || '' })); setCreateOpen(true) }}>+ Nộp Hồ sơ Vay</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Mã Hồ sơ</th>
              <th>Deal / Khách hàng</th>
              <th>Ngân hàng</th>
              <th className="right">Số tiền vay</th>
              <th className="right">LTV / Kỳ hạn / LS</th>
              <th>Số Bảo lãnh</th>
              <th>Trạng thái</th>
              <th>Ngày tạo</th>
              <th className="right">Xử lý</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(r => (
              <tr key={r.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/loans/${r.id}`)}>
                <td>
                  <Link to={`/loans/${r.id}`} onClick={e => e.stopPropagation()}><strong>{r.loanNo}</strong></Link>
                </td>
                <td><span className="pill">{r.dealCode}</span> <strong>{r.customerName}</strong></td>
                <td>{r.bankName}</td>
                <td className="right"><strong>{fmtMoney(r.loanAmount)}</strong></td>
                <td className="right">{r.ltvPct}% · {r.termMonths}T · {r.interestRatePct}%</td>
                <td>{r.guaranteeNo || '—'}</td>
                <td><Badge text={r.status} css={LOAN_CSS[r.status] || 'secondary'} /></td>
                <td>{fmtDateTime(r.createdAt)}</td>
                <td className="right" onClick={e => e.stopPropagation()}>
                  <div className="actions">
                    <Link className="btn xs" to={`/loans/${r.id}`}>Chi tiết →</Link>
                    {r.status === 'Submitted' && <button className="btn ghost xs" onClick={() => setActModal({ id: r.id, loanNo: r.loanNo, status: 'Appraised', guaranteeNo: '', rejectReason: '' })}>Thẩm định</button>}
                    {(r.status === 'Submitted' || r.status === 'Appraised') && <button className="btn teal xs" onClick={() => setActModal({ id: r.id, loanNo: r.loanNo, status: 'GuaranteeIssued', guaranteeNo: `BL-${r.bankCode}-${r.dealCode}`, rejectReason: '' })}>Cấp Bảo lãnh</button>}
                    {(r.status === 'GuaranteeIssued' || r.status === 'Appraised') && <button className="btn ghost xs" onClick={() => setActModal({ id: r.id, loanNo: r.loanNo, status: 'Disbursed', guaranteeNo: r.guaranteeNo || `BL-${r.dealCode}`, rejectReason: '' })}>Giải ngân</button>}
                    {r.status !== 'Disbursed' && r.status !== 'Rejected' && <button className="btn danger xs" onClick={() => setActModal({ id: r.id, loanNo: r.loanNo, status: 'Rejected', guaranteeNo: '', rejectReason: '' })}>Từ chối</button>}
                  </div>
                </td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={9} className="muted" style={{ padding: 20 }}>Chưa có hồ sơ vay nào.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination page={page} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p => setPage(p)} onPageSizeChange={sz => { setPage(1); setPageSize(sz) }} />

      {createOpen && (
        <Modal title="Nộp Hồ sơ Vay Ngân hàng" onClose={() => setCreateOpen(false)}>
          <form onSubmit={handleCreate}>
            <Field label="Thương vụ *">
              <select required value={form.dealId} onChange={e => setForm({ ...form, dealId: e.target.value })}>
                <option value="">-- Chọn Deal --</option>
                {deals.filter(d => d.status !== 3).map(d => <option key={d.id} value={d.id}>{d.code} — {d.buyerName || d.leadName}</option>)}
              </select>
            </Field>
            <div className="row">
              <Field label="Ngân hàng">
                <select value={form.bankCode} onChange={e => setForm({ ...form, bankCode: e.target.value })}>
                  <option value="TCB">Techcombank Auto</option>
                  <option value="VCB">Vietcombank</option>
                  <option value="VPB">VPBank Auto</option>
                  <option value="BIDV">BIDV</option>
                  <option value="VIB">VIB Auto</option>
                </select>
              </Field>
              <Field label="Số tiền vay (đ) *"><input type="number" required min={1000000} value={form.loanAmount} onChange={e => setForm({ ...form, loanAmount: e.target.value })} /></Field>
            </div>
            <div className="row">
              <Field label="Kỳ hạn (tháng)"><input type="number" value={form.termMonths} onChange={e => setForm({ ...form, termMonths: e.target.value })} /></Field>
              <Field label="Lãi suất (%/năm)"><input type="number" step="0.1" value={form.interestRatePct} onChange={e => setForm({ ...form, interestRatePct: e.target.value })} /></Field>
            </div>
            <Field label="Ghi chú"><input value={form.note} onChange={e => setForm({ ...form, note: e.target.value })} /></Field>
            <div className="actions" style={{ marginTop: 14 }}>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Nộp Hồ sơ</button>
            </div>
          </form>
        </Modal>
      )}

      {actModal && (
        <Modal title={`Cập nhật Hồ sơ Vay ${actModal.loanNo} -> ${actModal.status}`} onClose={() => setActModal(null)}>
          <form onSubmit={handleTransition}>
            {actModal.status !== 'Rejected' && (
              <Field label="Số Thư bảo lãnh Ngân hàng">
                <input value={actModal.guaranteeNo} onChange={e => setActModal({ ...actModal, guaranteeNo: e.target.value })} />
              </Field>
            )}
            {actModal.status === 'Rejected' && (
              <Field label="Lý do ngân hàng từ chối *">
                <textarea required rows={3} value={actModal.rejectReason} onChange={e => setActModal({ ...actModal, rejectReason: e.target.value })} />
              </Field>
            )}
            <div className="actions" style={{ marginTop: 14 }}>
              <button type="button" className="btn gray sm" onClick={() => setActModal(null)}>Hủy</button>
              <button type="submit" className="btn sm">Xác nhận</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}
