import React, { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, DEAL_STATUSES, fmtDate, fmtDateTime, fmtMoney } from '../api'
import { Badge, ConfirmModal, Field, Flash, Modal, Pagination } from '../components/Common'
import { DealFormModal } from './LeadDetailPage'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function DealsPage({ orgVersion, notify }) {
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [status, setStatus] = useState('')
  const [q, setQ] = useState('')
  const [openId, setOpenId] = useState(null)
  const [editDeal, setEditDeal] = useState(null)
  const [deleteTarget, setDeleteTarget] = useState(null)
  const [models, setModels] = useState([])
  const [provinces, setProvinces] = useState([])
  const [err, setErr] = useState('')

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
  useEffect(() => {
    api.models(false).then(r => setModels(r.data || []))
    api.calculatorPresets().then(r => setProvinces(r.data?.provinces || []))
    const p = new URLSearchParams(window.location.hash.split('?')[1] || '')
    if (p.get('open')) setOpenId(Number(p.get('open')))
  }, [orgVersion])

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
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Thương vụ &amp; Hợp đồng Bán xe</h1>
        <div className="sp" />
        <select style={{ maxWidth: 165 }} value={status} onChange={e => { setPage(1); setStatus(e.target.value) }}>
          <option value="">Tất cả trạng thái</option>
          {DEAL_STATUSES.map((s, i) => <option key={i} value={i}>{s}</option>)}
        </select>
        <input style={{ maxWidth: 210 }} placeholder="Tìm mã Deal / khách / VIN…" value={q}
          onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => { setPage(1); load(1, pageSize) }}>Tìm</button>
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
              <tr key={d.id} style={{ cursor: 'pointer' }} onClick={() => setOpenId(d.id)}>
                <td><strong>{d.code}</strong></td>
                <td>{d.buyerName || d.leadName}</td>
                <td>{d.modelName}</td>
                <td className="right"><strong>{fmtMoney(d.totalPayable)}</strong></td>
                <td className="right">{fmtMoney(d.remaining)}</td>
                <td>{d.vin || '—'}</td>
                <td><Badge text={d.statusText} css={d.statusCss} /></td>
                <td className="right" onClick={e => e.stopPropagation()}>
                  <div className="actions">
                    <button className="btn teal xs" onClick={e => printDeal(e, d)}>In Phiếu (.pdf)</button>
                    <Link className="btn ghost xs" to={`/handover?dealId=${d.id}`}>PDI Giao xe</Link>
                    {d.status !== 2 && <button className="btn gray xs" onClick={() => setEditDeal(d)}>Sửa</button>}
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

      {openId && (
        <DealDetailModal
          id={openId}
          onClose={() => setOpenId(null)}
          onChanged={() => load(page, pageSize)}
          notify={notify}
        />
      )}

      {editDeal && (
        <DealFormModal
          initial={editDeal}
          models={models}
          provinces={provinces}
          onClose={() => setEditDeal(null)}
          onSaved={msg => { setEditDeal(null); notify(true, msg); load(page, pageSize) }}
        />
      )}

      {deleteTarget && (
        <ConfirmModal
          title="Xác nhận xóa thương vụ"
          message={`Xóa thương vụ ${deleteTarget.code} của khách hàng ${deleteTarget.buyerName || deleteTarget.leadName}?`}
          onCancel={() => setDeleteTarget(null)}
          onConfirm={handleDelete}
        />
      )}
    </>
  )
}

function DealDetailModal({ id, onClose, onChanged, notify }) {
  const [d, setD] = useState(null)
  const [hc, setHc] = useState(null)
  const [assign, setAssign] = useState(false)
  const [swapOpen, setSwapOpen] = useState(false)
  const [availableUnits, setAvailableUnits] = useState([])
  const [swapVin, setSwapVin] = useState('')
  const [swapReason, setSwapReason] = useState('')
  const [cancelPrompt, setCancelPrompt] = useState(false)
  const [cancelReason, setCancelReason] = useState('')
  const [msg, setMsg] = useState(null)

  const load = async () => {
    const r = await api.deal(id)
    setD(r.data)
    api.getHandover(id).then(hr => setHc(hr.data)).catch(() => {})
  }
  useEffect(() => { load() }, [id])

  const openSwap = () => {
    api.availableVehicles(d?.modelId).then(r => setAvailableUnits(r.data || [])).catch(() => {})
    setSwapVin(''); setSwapReason('')
    setSwapOpen(true)
  }

  const doSwapVin = async (e) => {
    e.preventDefault()
    try {
      const r = await api.swapDealVin(id, swapVin, swapReason)
      flash(true, r.data.msg)
      setSwapOpen(false)
      load(); onChanged()
    } catch (ex) { flash(false, ex.message) }
  }

  const flash = (ok, text) => { setMsg({ ok, text }); notify(ok, text) }

  const act = async (to, reason = '', enforceChecklist = false) => {
    try {
      const res = await api.dealAction(id, to, reason, enforceChecklist)
      flash(true, res.data.msg || 'Đã cập nhật.')
      setCancelPrompt(false)
      load()
      onChanged()
    } catch (e) { flash(false, e.message) }
  }

  const completeWithChecklist = async () => {
    try {
      const res = await api.completeHandover(id)
      flash(true, res.data.msg)
      load()
      onChanged()
    } catch (e) { flash(false, e.message) }
  }

  if (!d) return <Modal title="Chi tiết thương vụ" onClose={onClose}><p className="muted">Đang tải…</p></Modal>

  return (
    <Modal title={`Thương vụ ${d.code}`} wide onClose={onClose}>
      <Flash msg={msg} />
      <div className="row" style={{ marginBottom: 10 }}>
        <Badge text={d.statusText} css={d.statusCss} />
        <span className="pill" style={{ flex: 'none' }}>{d.funnelText}</span>
        <span className="pill" style={{ flex: 'none' }}>{d.paymentMethodText}</span>
        {d.provinceCode && <span className="pill" style={{ flex: 'none' }}>Tỉnh ĐK: {d.provinceCode}</span>}
      </div>

      <dl className="dl">
        <dt>Khách hàng</dt><dd>{d.buyerName} · {d.buyerPhone}</dd>
        <dt>Xe</dt><dd>{d.modelName} {d.color ? `· ${d.color}` : ''}</dd>
        <dt>Giá sau CK (gồm VAT)</dt><dd>{fmtMoney(d.finalPrice)} <span className="muted">(VAT tách: {fmtMoney(d.vatAmount)})</span></dd>
        <dt>Trước bạ + Biển + BH + PK</dt><dd>{fmtMoney(d.registrationFee + d.plateFee + d.insuranceAmount + d.accessoriesAmount)}</dd>
        <dt style={{ fontWeight: 700 }}>Tổng lăn bánh</dt><dd style={{ fontWeight: 700, color: 'var(--brand)' }}>{fmtMoney(d.totalPayable)}</dd>
        <dt>Đã cọc</dt><dd>{fmtMoney(d.depositAmount)}</dd>
        <dt>Còn phải thu</dt><dd style={{ color: 'var(--warning)', fontWeight: 700 }}>{fmtMoney(d.remaining)}</dd>
        <dt>Hẹn giao</dt><dd>{fmtDate(d.expectedDelivery)}</dd>
        {d.vin && <><dt>VIN / Máy / Khung</dt><dd><strong>{d.vin}</strong> · {d.engineNo} / {d.chassisNo} · Biển: {d.licensePlate || '—'}</dd></>}
        {d.deliveredAt && <><dt>Ngày giao</dt><dd>{fmtDateTime(d.deliveredAt)}</dd></>}
        {d.einvoiceNo && <><dt>HĐĐT TT78</dt><dd>{d.einvoiceNo}</dd></>}
        {d.insurancePolicyCode && <><dt>Bảo hiểm TNDS</dt><dd>{d.insurancePolicyCode} <span className="muted">(MiniInsurance)</span></dd></>}
        {d.warrantyStampCode && <><dt>Tem chính hãng</dt><dd>{d.warrantyStampCode} <span className="muted">(MiniStamp)</span></dd></>}
        {d.loyaltyInfo && <><dt>Điểm thưởng</dt><dd>{d.loyaltyInfo} <span className="muted">(MiniLoyalty)</span></dd></>}
        {d.cancelReason && <><dt>Lý do hủy</dt><dd style={{ color: 'var(--danger)' }}>{d.cancelReason}</dd></>}
      </dl>

      {hc && (
        <div className="card" style={{ background: '#f8fafc', marginTop: 12, padding: 12 }}>
          <div className="row">
            <strong>Tiến độ PDI &amp; Checklist Giao xe: {hc.pdiPassedCount}/{hc.pdiTotalCount} hạng mục</strong>
            <span className={`badge ${hc.isReady ? 'success' : 'warning'}`} style={{ flex: 'none' }}>
              {hc.isReady ? 'Đủ điều kiện giao' : 'Còn điều kiện chờ'}
            </span>
            <Link className="btn teal xs" style={{ flex: 'none' }} to={`/handover?dealId=${d.id}`} onClick={onClose}>
              Mở Checklist PDI &amp; Bàn giao →
            </Link>
          </div>
          {!hc.isReady && hc.blockingReasons?.length > 0 && (
            <div className="muted" style={{ fontSize: 12, marginTop: 6 }}>
              Cần hoàn thiện: {hc.blockingReasons.join(' ')}
            </div>
          )}
        </div>
      )}

      <div className="section-t">Thao tác quy trình</div>
      <div className="actions" style={{ justifyContent: 'flex-start' }}>
        <button className="btn teal sm" onClick={() => api.exportDealProposalPdf(d.id, d.code).catch(e => flash(false, e.message))}>
          In Phiếu chốt Deal (.pdf)
        </button>
        {d.status === 0 && <button className="btn sm" onClick={() => act(1)}>Ghi nhận đặt cọc</button>}
        {d.status === 1 && <button className="btn ghost sm" onClick={() => setAssign(true)}>{d.vin ? 'Sửa định danh VIN' : 'Gán xe (VIN)'}</button>}
        {d.status === 1 && d.vin && <button className="btn warn sm" onClick={openSwap}>Đổi VIN từ Kho</button>}
        {d.status === 1 && (
          <button className="btn sm" disabled={!d.vin || !hc?.isReady} onClick={completeWithChecklist}>
            Hoàn tất Giao xe (Guard PDI)
          </button>
        )}
        {(d.status === 0 || d.status === 1) && (
          <button className="btn danger sm" onClick={() => setCancelPrompt(true)}>Hủy thương vụ</button>
        )}
      </div>

      {assign && (
        <AssignFormModal
          id={id}
          initial={d}
          onClose={() => setAssign(false)}
          onSaved={() => { setAssign(false); flash(true, 'Đã gán VIN xe cho thương vụ.'); load(); onChanged() }}
        />
      )}

      {swapOpen && (
        <Modal title={`Đổi số VIN xe trong kho — ${d.code}`} onClose={() => setSwapOpen(false)}>
          <form onSubmit={doSwapVin}>
            <div className="muted" style={{ fontSize: 12.5, marginBottom: 8 }}>
              VIN hiện tại (<strong>{d.vin}</strong>) sẽ được trả về trạng thái <strong>InStock</strong> và các cờ kiểm định PDI sẽ reset để KTV xác minh lại VIN mới.
            </div>
            <Field label={`Chọn xe sẵn kho (${availableUnits.length} xe khả dụng)`}>
              <select value={swapVin} onChange={e => setSwapVin(e.target.value)}>
                <option value="">-- Chọn hoặc nhập tay bên dưới --</option>
                {availableUnits.map(u => <option key={u.vin} value={u.vin}>{u.vin} · {u.modelName} ({u.exteriorColor}) — {u.branchCode}</option>)}
              </select>
            </Field>
            <Field label="Số VIN mới *"><input required value={swapVin} onChange={e => setSwapVin(e.target.value)} /></Field>
            <Field label="Lý do đổi VIN *"><textarea required rows={2} value={swapReason} onChange={e => setSwapReason(e.target.value)} placeholder="VD: Khách đổi màu Trắng Ngọc / xe cũ chuyển bảo dưỡng..." /></Field>
            <div style={{ marginTop: 12 }} className="actions">
              <button type="button" className="btn gray sm" onClick={() => setSwapOpen(false)}>Đóng</button>
              <button type="submit" className="btn warn sm">Xác nhận Đổi VIN</button>
            </div>
          </form>
        </Modal>
      )}

      {cancelPrompt && (
        <Modal title="Xác nhận hủy thương vụ" onClose={() => setCancelPrompt(false)}>
          <Field label="Lý do hủy *">
            <textarea rows={3} value={cancelReason} onChange={e => setCancelReason(e.target.value)}
              placeholder="VD: Khách thay đổi dòng xe / không đủ điều kiện giải ngân..." />
          </Field>
          <div style={{ marginTop: 12 }} className="actions">
            <button className="btn gray sm" onClick={() => setCancelPrompt(false)}>Đóng</button>
            <button className="btn danger sm" onClick={() => {
              if (!cancelReason.trim()) { flash(false, 'Cần nhập lý do hủy thương vụ.'); return }
              act(3, cancelReason)
            }}>Xác nhận hủy</button>
          </div>
        </Modal>
      )}
    </Modal>
  )
}

function AssignFormModal({ id, initial, onClose, onSaved }) {
  const [f, setF] = useState({
    vin: initial?.vin || '',
    engineNo: initial?.engineNo || '',
    chassisNo: initial?.chassisNo || '',
    color: initial?.color || '',
    licensePlate: initial?.licensePlate || ''
  })
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })
  const save = async (e) => {
    e.preventDefault()
    try { await api.assignVehicle(id, f); onSaved() }
    catch (ex) { setErr(ex.message) }
  }
  return (
    <Modal title="Gán định danh xe (VIN)" onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <form onSubmit={save}>
        <Field label="Số VIN *"><input value={f.vin} onChange={e => up('vin', e.target.value)} /></Field>
        <div className="row">
          <Field label="Số máy"><input value={f.engineNo} onChange={e => up('engineNo', e.target.value)} /></Field>
          <Field label="Số khung"><input value={f.chassisNo} onChange={e => up('chassisNo', e.target.value)} /></Field>
        </div>
        <div className="row">
          <Field label="Màu xe"><input value={f.color} onChange={e => up('color', e.target.value)} /></Field>
          <Field label="Biển số"><input value={f.licensePlate} onChange={e => up('licensePlate', e.target.value)} /></Field>
        </div>
        <div style={{ marginTop: 14 }} className="actions">
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm">Lưu định danh xe</button>
        </div>
      </form>
    </Modal>
  )
}
