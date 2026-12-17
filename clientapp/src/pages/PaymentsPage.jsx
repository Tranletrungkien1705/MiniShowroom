import React, { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash, InlineShowroomMediaBlock, Modal, Pagination, buildShowroomSvgDataUrl, loadShowroomMediaBundle, resolveShowroomThumb, saveShowroomMediaBundle } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function PaymentsPage({ orgVersion, notify }) {
  const navigate = useNavigate()
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [receiptType, setReceiptType] = useState('')
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')
  const [createOpen, setCreateOpen] = useState(false)
  const [deals, setDeals] = useState([])
  const [form, setForm] = useState({ dealId: '', receiptType: 'Deposit', paymentMethod: 'VietQR', amount: 50000000, bankRefNo: '', note: '' })
  const [createMedia, setCreateMedia] = useState({ images: '', videos: '', pdfs: '' })

  const load = async (pg = page, sz = pageSize) => {
    setErr('')
    try {
      const r = await api.payments({ receiptType, q, page: pg, pageSize: sz })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? pg)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { load(page, pageSize) }, [receiptType, page, pageSize, orgVersion])
  useEffect(() => {
    api.deals(null, '', null).then(r => setDeals(Array.isArray(r.data) ? r.data : (r.data?.items || []))).catch(() => {})
  }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Sổ Phiếu thu Đặt cọc & Đối soát VietQR Ngân hàng',
      subtitle: `Trang ${page}/${totalPages} · Tổng ${total} phiếu thu`,
      columns: ['Số Phiếu', 'Mã Deal', 'Khách hàng', 'Loại phiếu', 'Phương thức', 'Mã tham chiếu', 'Số tiền', 'Đối soát', 'Thời gian'],
      rows: rows.map(r => [r.receiptNo, r.dealCode, r.customerName, r.receiptType, r.paymentMethod, r.bankRefNo || '—', r.amount, r.verificationStatus, fmtDateTime(r.createdAt)])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-PhieuThu-VietQR-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-PhieuThu-VietQR-${today}.pdf` })
    }
  }, [rows, page, totalPages, total])

  const handleCreate = async (e) => {
    e.preventDefault()
    try {
      const res = await api.createPayment(Number(form.dealId), {
        receiptType: form.receiptType, paymentMethod: form.paymentMethod,
        amount: Number(form.amount) || 0, bankRefNo: form.bankRefNo, note: form.note
      })
      if (res?.data?.id) saveShowroomMediaBundle(`payment:${res.data.id}`, createMedia)
      notify(true, `Đã lập phiếu thu ${res.data.receiptNo} (Chờ kế toán đối soát)`)
      setCreateOpen(false)
      setCreateMedia({ images: '', videos: '', pdfs: '' })
      load(1, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  const verify = async (r) => {
    try {
      await api.verifyPayment(r.id)
      notify(true, `Đã đối soát tiền về cho ${r.receiptNo} (${r.dealCode})`)
      load(page, pageSize)
    } catch (ex) { notify(false, ex.message) }
  }

  return (
    <div data-no-row-detail="true">
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>Phiếu thu &amp; Đối soát Ngân hàng (Payment Receipts)</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>Bấm vào phiếu thu để mở biên lai chi tiết, in/xuất PDF, VietQR và đối soát mở khóa DepositCleared trên PDI</div>
        </div>
        <div className="sp" />
        <select style={{ maxWidth: 165 }} value={receiptType} onChange={e => { setPage(1); setReceiptType(e.target.value) }}>
          <option value="">Tất cả loại phiếu</option>
          <option value="Deposit">Deposit (Đặt cọc)</option>
          <option value="Counterpart">Counterpart (Đối ứng)</option>
          <option value="BankDisbursement">BankDisbursement (Giải ngân)</option>
          <option value="TradeInOffset">TradeInOffset (Đổi xe cũ)</option>
          <option value="Refund">Refund (Hoàn tiền)</option>
        </select>
        <input style={{ maxWidth: 190 }} placeholder="Tìm số phiếu, Deal, KH…" value={q} onChange={e => setQ(e.target.value)} />
        <button className="btn ghost sm" onClick={() => load(1, pageSize)}>Tìm</button>
        <button className="btn sm" onClick={() => { setForm(f => ({ ...f, dealId: deals[0]?.id || '' })); setCreateOpen(true) }}>+ Lập Phiếu thu</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th style={{ width: 56 }}>Chứng từ</th>
              <th>Số Phiếu</th>
              <th>Thương vụ</th>
              <th>Khách hàng</th>
              <th>Loại phiếu</th>
              <th>Phương thức</th>
              <th>Mã tham chiếu</th>
              <th className="right">Số tiền</th>
              <th>Đối soát</th>
              <th>Thời gian</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(r => {
              const pMedia = loadShowroomMediaBundle(`payment:${r.id}`)
              const pThumb = resolveShowroomThumb(pMedia.images, { title: r.receiptNo, code: r.dealCode, subtitle: fmtMoney(r.amount), kind: 'payment' })
              return (
              <tr key={r.id} style={{ cursor: 'pointer' }} onClick={() => navigate(`/payments/${r.id}`)}>
                <td onClick={e => e.stopPropagation()}>
                  <img
                    src={pThumb}
                    alt={r.receiptNo}
                    style={{ width: 44, height: 32, objectFit: 'cover', borderRadius: 6, border: '1px solid var(--border)', display: 'block', background: '#f8fafc' }}
                    onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = buildShowroomSvgDataUrl({ title: r.receiptNo, code: r.dealCode, kind: 'payment' }) }}
                  />
                </td>
                <td>
                  <Link to={`/payments/${r.id}`} onClick={e => e.stopPropagation()}><strong>{r.receiptNo}</strong></Link>
                </td>
                <td><span className="pill">{r.dealCode}</span></td>
                <td>{r.customerName}</td>
                <td><Badge text={r.receiptType} css={r.receiptType === 'Refund' ? 'danger' : 'primary'} /></td>
                <td>{r.paymentMethod}</td>
                <td>{r.bankRefNo || '—'}</td>
                <td className="right"><strong>{fmtMoney(r.amount)}</strong></td>
                <td><Badge text={r.verificationStatus} css={r.verificationStatus === 'Verified' ? 'success' : 'warning'} /></td>
                <td>{fmtDateTime(r.createdAt)}</td>
                <td className="right" onClick={e => e.stopPropagation()}>
                  <div className="actions">
                    <Link className="btn xs" to={`/payments/${r.id}`}>Chi tiết →</Link>
                    {r.verificationStatus !== 'Verified' ? (
                      <button className="btn ghost xs" onClick={() => verify(r)}>Xác nhận tiền về</button>
                    ) : (
                      <span className="muted" style={{ fontSize: 11.5 }}>{r.verifiedBy || 'Kế toán'}</span>
                    )}
                  </div>
                </td>
              </tr>
            )})}
            {rows.length === 0 && <tr><td colSpan={11} className="muted" style={{ padding: 20 }}>Chưa có phiếu thu nào.</td></tr>}
          </tbody>
        </table>
      </div>

      <Pagination page={page} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p => setPage(p)} onPageSizeChange={sz => { setPage(1); setPageSize(sz) }} />

      {createOpen && (
        <Modal title="Lập Phiếu thu / Đặt cọc mới" onClose={() => setCreateOpen(false)}>
          <form onSubmit={handleCreate}>
            <Field label="Thương vụ (Deal) *">
              <select required value={form.dealId} onChange={e => setForm({ ...form, dealId: e.target.value })}>
                <option value="">-- Chọn Deal --</option>
                {deals.filter(d => d.status !== 3).map(d => <option key={d.id} value={d.id}>{d.code} — {d.buyerName || d.leadName} ({fmtMoney(d.totalPayable)})</option>)}
              </select>
            </Field>
            <div className="row">
              <Field label="Loại phiếu">
                <select value={form.receiptType} onChange={e => setForm({ ...form, receiptType: e.target.value })}>
                  <option value="Deposit">Deposit (Đặt cọc)</option>
                  <option value="Counterpart">Counterpart (Đối ứng)</option>
                  <option value="BankDisbursement">BankDisbursement (Giải ngân)</option>
                  <option value="TradeInOffset">TradeInOffset (Bù trừ xe cũ)</option>
                </select>
              </Field>
              <Field label="Phương thức">
                <select value={form.paymentMethod} onChange={e => setForm({ ...form, paymentMethod: e.target.value })}>
                  <option value="VietQR">VietQR</option>
                  <option value="Chuyển khoản NH">Chuyển khoản NH</option>
                  <option value="Tiền mặt">Tiền mặt</option>
                  <option value="Thẻ POS">Thẻ POS</option>
                </select>
              </Field>
            </div>
            <div className="row">
              <Field label="Số tiền (đ) *"><input type="number" required min={1000} value={form.amount} onChange={e => setForm({ ...form, amount: e.target.value })} /></Field>
              <Field label="Mã tham chiếu FT / RefNo"><input value={form.bankRefNo} onChange={e => setForm({ ...form, bankRefNo: e.target.value })} placeholder="VD: FT2603001" /></Field>
            </div>
            <Field label="Ghi chú"><input value={form.note} onChange={e => setForm({ ...form, note: e.target.value })} /></Field>
            <InlineShowroomMediaBlock
              title={form.bankRefNo || 'Chứng từ VietQR'}
              heading="Ảnh UNC / Video xác nhận / Biên lai PDF"
              fallbackMeta={{ title: 'Chứng từ Thu cọc', code: form.bankRefNo || 'VietQR', kind: 'payment' }}
              bundle={createMedia}
              onChange={setCreateMedia}
            />
            {(form.paymentMethod === 'VietQR' || form.paymentMethod === 'Chuyển khoản NH') && (
              <div style={{ background: '#f0f9ff', border: '1px solid #bae6fd', borderRadius: 10, padding: 12, display: 'flex', gap: 12, alignItems: 'center', marginTop: 10 }}>
                <svg width="62" height="62" viewBox="0 0 64 64" aria-label="VietQR Showroom">
                  <rect width="64" height="64" rx="6" fill="#fff" stroke="#0284c7" strokeWidth="2" />
                  <rect x="8" y="8" width="16" height="16" fill="#0f172a" />
                  <rect x="40" y="8" width="16" height="16" fill="#0f172a" />
                  <rect x="8" y="40" width="16" height="16" fill="#0f172a" />
                  <rect x="28" y="28" width="8" height="8" fill="#0284c7" />
                  <rect x="40" y="34" width="14" height="6" fill="#0f172a" />
                  <rect x="30" y="42" width="18" height="14" fill="#0f172a" />
                </svg>
                <div style={{ fontSize: 12 }}>
                  <div style={{ fontWeight: 700, color: '#0369a1' }}>Mã VietQR Thu cọc Showroom 3S</div>
                  <div>Techcombank · STK: <strong>1903888999002</strong></div>
                  <div>Số tiền: <strong>{fmtMoney(Number(form.amount) || 0)}</strong> · Nội dung: <strong>COC {deals.find(d => String(d.id) === String(form.dealId))?.code || 'DEAL'}</strong></div>
                </div>
              </div>
            )}
            <div className="actions" style={{ marginTop: 14 }}>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm">Lưu Phiếu thu</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  )
}
