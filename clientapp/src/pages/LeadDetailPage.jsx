import { ShowroomPending } from '../components/showroomMotion.jsx'
import React, { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { api, fmtDate, fmtDateTime, fmtMoney, FUNNEL_STAGES, PAYMETHODS } from '../api'
import { Badge, ConfirmModal, Field, Flash, Modal } from '../components/Common'
import { LeadFormModal } from './LeadsPage'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const CORE_FUNNEL = FUNNEL_STAGES.filter(s => s.id <= 6)

export default function LeadDetailPage({ orgVersion, notify }) {
  const { id } = useParams()
  const [d, setD] = useState(null)
  const [models, setModels] = useState([])
  const [provinces, setProvinces] = useState([])
  const [editShow, setEditShow] = useState(false)
  const [tdModal, setTdModal] = useState(null) // null | {} | testdrive
  const [tdDelete, setTdDelete] = useState(null)
  const [dealShow, setDealShow] = useState(false)
  const [lostModal, setLostModal] = useState(null) // null | { to: 7|8 }
  const [lostReason, setLostReason] = useState('')
  const [err, setErr] = useState('')

  const load = () => api.lead(id).then(r => setD(r.data)).catch(e => setErr(e.message))
  useEffect(() => {
    load()
    api.models(true).then(r => setModels(r.data || []))
    api.calculatorPresets().then(r => setProvinces(r.data?.provinces || []))
  }, [id, orgVersion])

  useVinaPageExport(() => {
    const lItem = d?.lead
    const tdRows = (d?.testDrives || []).map(t => ['Lịch lái thử', t.modelName, fmtDateTime(t.scheduledAt), t.statusText, t.driverLicenseNo || '—'])
    const dlRows = (d?.deals || []).map(dl => ['Thương vụ / Deal', `${dl.code} · ${dl.modelName}`, fmtMoney(dl.totalPayable), dl.statusText, dl.vin || '—'])
    const profRows = lItem ? [['Hồ sơ khách hàng', `${lItem.code} · ${lItem.name}`, `${lItem.phone} · ${lItem.provinceCode || 'HN'}`, lItem.funnelText || lItem.stageText, lItem.salesPerson || '—']] : []
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: lItem ? `Hồ sơ Chi tiết Khách hàng ${lItem.code} — ${lItem.name}` : 'Hồ sơ Chi tiết Khách hàng',
      subtitle: lItem ? `SĐT: ${lItem.phone} · Xe quan tâm: ${lItem.modelName || '—'} · Giai đoạn: ${lItem.funnelText || lItem.stageText}` : '',
      columns: ['Hạng mục', 'Thông tin chi tiết', 'Giá trị / Thời gian', 'Trạng thái', 'Tham chiếu'],
      rows: [...profRows, ...tdRows, ...dlRows]
    }
    return {
      title: payload.title,
      onExportExcel: lItem ? () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-KhachHang-${lItem.code}-${today}.xlsx` }) : null,
      onExportPdf: lItem ? () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-KhachHang-${lItem.code}-${today}.pdf` }) : null
    }
  }, [d])

  if (!d) return err ? <Flash msg={{ ok: false, text: err }} /> : <ShowroomPending label="Đang tải chi tiết khách hàng…" />
  const l = d.lead
  const curFunnel = l.funnelStage ?? 0

  const handleTransition = async (toStage, reason = '') => {
    try {
      const res = await api.transitionFunnel(id, toStage, reason)
      notify(true, res.data.msg)
      setLostModal(null)
      setLostReason('')
      load()
    } catch (e) { notify(false, e.message) }
  }

  const handleTdStatus = async (tdId, status) => {
    try {
      await api.setTdStatus(tdId, status)
      notify(true, 'Đã cập nhật trạng thái lái thử.')
      load()
    } catch (e) { notify(false, e.message) }
  }

  const handleTdDelete = async () => {
    if (!tdDelete) return
    try {
      await api.deleteTestDrive(tdDelete.id)
      notify(true, 'Đã xóa lịch lái thử.')
      setTdDelete(null)
      load()
    } catch (e) { notify(false, e.message) }
  }

  const nextStages = (() => {
    if (curFunnel === 0) return [1, 3]
    if (curFunnel === 1) return [2, 3]
    if (curFunnel === 2) return [3, 4]
    if (curFunnel === 3) return [4]
    if (curFunnel === 4) return [5, 6]
    if (curFunnel === 5) return [6]
    if (curFunnel === 7 || curFunnel === 8) return [0]
    return []
  })()

  return (
    <>
      <div className="toolbar">
        <Link to="/leads" className="btn gray sm">← Danh sách KH</Link>
        <h1 style={{ margin: 0 }}>{l.name} <span className="pill">{l.code}</span></h1>
        <Badge text={l.funnelText || l.stageText} css={l.funnelCss || l.stageCss} />
        <div className="sp" />
        <button className="btn ghost sm" onClick={() => setEditShow(true)}>Sửa hồ sơ</button>
      </div>

      {/* 7-Stage Interactive Showroom Funnel State Machine */}
      <div className="card">
        <div className="row" style={{ marginBottom: 8 }}>
          <h2 style={{ margin: 0, flex: 1 }}>Máy trạng thái Phễu Showroom 7 giai đoạn</h2>
          {curFunnel < 6 && (
            <div className="actions">
              <button className="btn danger xs" onClick={() => setLostModal({ to: 7 })}>Đánh dấu Mất khách</button>
              <button className="btn gray xs" onClick={() => setLostModal({ to: 8 })}>Hủy hợp đồng</button>
            </div>
          )}
        </div>
        <div className="stage-stepper">
          {CORE_FUNNEL.map(s => {
            const cls = curFunnel === s.id ? 'active' : (curFunnel > s.id && curFunnel <= 6 ? 'done' : '')
            return <div key={s.id} className={`stage-step ${cls}`}>{s.name}</div>
          })}
          {(curFunnel === 7 || curFunnel === 8) && (
            <div className="stage-step lost">{curFunnel === 7 ? 'Mất khách' : 'Đã hủy'} {l.lostReason ? `(${l.lostReason})` : ''}</div>
          )}
        </div>
        {nextStages.length > 0 && (
          <div className="row" style={{ marginTop: 10, justifyContent: 'flex-start' }}>
            <span className="muted" style={{ flex: 'none', fontSize: 12.5 }}>Bước hợp lệ tiếp theo:</span>
            {nextStages.map(ns => {
              const info = FUNNEL_STAGES.find(x => x.id === ns)
              return (
                <button key={ns} className="btn sm" style={{ flex: 'none' }} onClick={() => handleTransition(ns)}>
                  {curFunnel >= 7 ? 'Mở lại hồ sơ → Tiếp nhận' : `Chuyển: ${info?.name}`}
                </button>
              )
            })}
          </div>
        )}
      </div>

      <div className="grid-2">
        <div className="card">
          <h2>Thông tin khách hàng</h2>
          <dl className="dl">
            <dt>SĐT</dt><dd>{l.phone}</dd>
            <dt>Email</dt><dd>{l.email || '—'}</dd>
            <dt>CCCD / CMND</dt><dd>{l.identityNo || '—'}</dd>
            <dt>Địa chỉ</dt><dd>{l.address || '—'} {l.provinceCode ? `(${l.provinceCode})` : ''}</dd>
            <dt>Nguồn Lead</dt><dd>{l.sourceText}</dd>
            <dt>Xe quan tâm</dt><dd>{l.modelName || '—'}</dd>
            <dt>NV Tư vấn</dt><dd>{l.salesPerson || '—'}</dd>
            <dt>Ghi chú</dt><dd>{l.note || '—'}</dd>
            <dt>Ngày tạo</dt><dd>{fmtDate(l.createdAt)}</dd>
          </dl>
        </div>

        <div>
          <div className="card">
            <div className="row" style={{ marginBottom: 8 }}>
              <h2 style={{ margin: 0, flex: 1 }}>Lịch Lái thử ({d.testDrives.length})</h2>
              <button className="btn sm" style={{ flex: 'none' }} onClick={() => setTdModal({})}>+ Đặt lịch</button>
            </div>
            {d.testDrives.length === 0 ? <p className="muted">Chưa có lịch lái thử.</p> : (
              <table>
                <tbody>
                  {d.testDrives.map(t => (
                    <tr key={t.id}>
                      <td>
                        <strong>{t.modelName}</strong>
                        <div className="muted" style={{ fontSize: 12 }}>{fmtDateTime(t.scheduledAt)} {t.driverLicenseNo ? `· GPLX: ${t.driverLicenseNo}` : ''}</div>
                      </td>
                      <td><Badge text={t.statusText} css={t.statusCss} /></td>
                      <td className="right">
                        <div className="actions">
                          {t.status === 0 && (
                            <>
                              <button className="btn teal xs" onClick={() => handleTdStatus(t.id, 1)}>Hoàn thành</button>
                              <button className="btn warn xs" onClick={() => handleTdStatus(t.id, 2)}>Không đến</button>
                              <button className="btn gray xs" onClick={() => handleTdStatus(t.id, 3)}>Hủy</button>
                            </>
                          )}
                          <button className="btn gray xs" onClick={() => setTdModal(t)}>Sửa</button>
                          <button className="btn danger xs" onClick={() => setTdDelete(t)}>Xóa</button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>

          <div className="card">
            <div className="row" style={{ marginBottom: 8 }}>
              <h2 style={{ margin: 0, flex: 1 }}>Thương vụ / Báo giá ({d.deals.length})</h2>
              <button className="btn sm" style={{ flex: 'none' }} onClick={() => setDealShow(true)}>+ Tạo báo giá</button>
            </div>
            {d.deals.length === 0 ? <p className="muted">Chưa có thương vụ.</p> : (
              <table>
                <tbody>
                  {d.deals.map(dl => (
                    <tr key={dl.id}>
                      <td><Link to={`/deals/${dl.id}`}><strong>{dl.code}</strong></Link></td>
                      <td>{dl.modelName}</td>
                      <td className="right">{fmtMoney(dl.totalPayable)}</td>
                      <td className="right"><Badge text={dl.statusText} css={dl.statusCss} /></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
        </div>
      </div>

      {editShow && (
        <LeadFormModal
          initial={l}
          models={models}
          provinces={provinces}
          onClose={() => setEditShow(false)}
          onSaved={msg => { setEditShow(false); notify(true, msg); load() }}
        />
      )}

      {tdModal !== null && (
        <TestDriveFormModal
          leadId={Number(id)}
          initial={tdModal}
          models={models}
          defaultModelId={l.modelId}
          onClose={() => setTdModal(null)}
          onSaved={msg => { setTdModal(null); notify(true, msg); load() }}
        />
      )}

      {tdDelete && (
        <ConfirmModal
          title="Xóa lịch lái thử"
          message={`Xóa lịch lái thử xe ${tdDelete.modelName} lúc ${fmtDateTime(tdDelete.scheduledAt)}?`}
          onCancel={() => setTdDelete(null)}
          onConfirm={handleTdDelete}
        />
      )}

      {dealShow && (
        <DealFormModal
          leadId={Number(id)}
          leadProvince={l.provinceCode || 'HN'}
          models={models}
          provinces={provinces}
          interestedModelId={l.modelId}
          onClose={() => setDealShow(false)}
          onSaved={msg => { setDealShow(false); notify(true, msg); load() }}
        />
      )}

      {lostModal && (
        <Modal title={lostModal.to === 7 ? 'Ghi nhận Mất khách (Lost)' : 'Hủy hợp đồng'} onClose={() => setLostModal(null)}>
          <Field label="Lý do bắt buộc *">
            <textarea rows={3} placeholder="VD: Khách chuyển sang xe đối thủ, không đạt hạn mức vay ngân hàng..."
              value={lostReason} onChange={e => setLostReason(e.target.value)} />
          </Field>
          <div style={{ marginTop: 14 }} className="actions">
            <button className="btn gray sm" onClick={() => setLostModal(null)}>Quay lại</button>
            <button className="btn danger sm" onClick={() => handleTransition(lostModal.to, lostReason)}>Xác nhận</button>
          </div>
        </Modal>
      )}
    </>
  )
}

export function TestDriveFormModal({ leadId, initial, models, defaultModelId, leads = [], onClose, onSaved, canSave }) {
  const isEdit = Boolean(initial?.id)
  const [f, setF] = useState({
    leadId: initial?.leadId || leadId || leads[0]?.id || '',
    modelId: initial?.modelId || defaultModelId || models[0]?.id || '',
    scheduledAt: initial?.scheduledAt ? initial.scheduledAt.slice(0, 16) : '',
    status: initial?.status ?? 0,
    driverLicenseNo: initial?.driverLicenseNo || '',
    salesPerson: initial?.salesPerson || '',
    odoStart: initial?.odoStart ?? '',
    odoEnd: initial?.odoEnd ?? '',
    feedbackScore: initial?.feedbackScore ?? '',
    note: initial?.note || ''
  })
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })

  const save = async (e) => {
    e.preventDefault()
    if (canSave !== undefined && (typeof canSave !== 'function' || !canSave())) { setErr('Lịch hoặc phạm vi đã thay đổi. Mở lại từ danh sách hiện tại.'); return }
    if (!f.modelId || (!isEdit && !f.leadId)) { setErr('Cần chọn khách hàng và mẫu xe.'); return }
    try {
      const iso = f.scheduledAt && f.scheduledAt.length === 16 ? f.scheduledAt + ':00' : (f.scheduledAt || new Date(Date.now() + 86400000).toISOString())
      if (isEdit) {
        await api.updateTestDrive(initial.id, {
          modelId: Number(f.modelId),
          scheduledAt: iso,
          status: Number(f.status),
          driverLicenseNo: f.driverLicenseNo,
          salesPerson: f.salesPerson,
          odoStart: f.odoStart === '' ? null : Number(f.odoStart),
          odoEnd: f.odoEnd === '' ? null : Number(f.odoEnd),
          feedbackScore: f.feedbackScore === '' ? null : Number(f.feedbackScore),
          note: f.note
        })
        onSaved('Đã cập nhật lịch lái thử.')
      } else {
        await api.bookTestDrive({
          leadId: Number(f.leadId),
          modelId: Number(f.modelId),
          scheduledAt: iso,
          driverLicenseNo: f.driverLicenseNo,
          salesPerson: f.salesPerson,
          note: f.note
        })
        onSaved('Đã đặt lịch lái thử.')
      }
    } catch (ex) { setErr(ex.message) }
  }

  return (
    <Modal title={isEdit ? 'Cập nhật Lịch lái thử' : 'Đặt lịch lái thử'} onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <form onSubmit={save}>
        {!leadId && !isEdit && leads.length > 0 && (
          <Field label="Khách hàng *">
            <select value={f.leadId} onChange={e => up('leadId', e.target.value)}>
              {leads.map(l => <option key={l.id} value={l.id}>{l.code} — {l.name} ({l.phone})</option>)}
            </select>
          </Field>
        )}
        <div className="row">
          <Field label="Mẫu xe *">
            <select value={f.modelId} onChange={e => up('modelId', e.target.value)}>
              {models.length === 0 && <option value="">-- Chưa có mẫu xe --</option>}
              {models.map(m => <option key={m.id} value={m.id}>{m.name} ({m.code})</option>)}
            </select>
          </Field>
          <Field label="Thời gian hẹn">
            <input type="datetime-local" value={f.scheduledAt} onChange={e => up('scheduledAt', e.target.value)} />
          </Field>
        </div>
        <div className="row">
          <Field label="Số GPLX khách hàng"><input value={f.driverLicenseNo} onChange={e => up('driverLicenseNo', e.target.value)} /></Field>
          <Field label="NV phụ trách"><input value={f.salesPerson} onChange={e => up('salesPerson', e.target.value)} /></Field>
        </div>
        {isEdit && (
          <div className="row">
            <Field label="Trạng thái">
              <select value={f.status} onChange={e => up('status', e.target.value)}>
                <option value={0}>Đã hẹn</option>
                <option value={1}>Hoàn thành</option>
                <option value={2}>Không đến</option>
                <option value={3}>Đã hủy</option>
              </select>
            </Field>
            <Field label="ODO đầu"><input type="number" value={f.odoStart} onChange={e => up('odoStart', e.target.value)} /></Field>
            <Field label="ODO cuối"><input type="number" value={f.odoEnd} onChange={e => up('odoEnd', e.target.value)} /></Field>
            <Field label="Điểm CSAT (1-5)"><input type="number" min={1} max={5} value={f.feedbackScore} onChange={e => up('feedbackScore', e.target.value)} /></Field>
          </div>
        )}
        <Field label="Ghi chú"><input value={f.note} onChange={e => up('note', e.target.value)} /></Field>
        <div style={{ marginTop: 14 }} className="actions">
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm">{isEdit ? 'Lưu lịch' : 'Đặt lịch'}</button>
        </div>
      </form>
    </Modal>
  )
}

export function DealFormModal({ leadId, leadProvince = 'HN', initial, models, provinces = [], interestedModelId, onClose, onSaved }) {
  const isEdit = Boolean(initial?.id)
  const [f, setF] = useState({
    modelId: initial?.modelId || interestedModelId || models[0]?.id || '',
    provinceCode: initial?.provinceCode || leadProvince || 'HN',
    price: initial?.price ?? '',
    discount: initial?.discount ?? 0,
    depositAmount: initial?.depositAmount ?? 0,
    accessoriesAmount: initial?.accessoriesAmount ?? 10000000,
    paymentMethod: initial?.paymentMethod ?? 0,
    bankName: initial?.bankName || 'Techcombank',
    loanAmount: initial?.loanAmount ?? 0,
    loanTermMonths: initial?.loanTermMonths ?? 60,
    annualInterestRate: initial?.annualInterestRate ?? 7.9,
    expectedDelivery: initial?.expectedDelivery ? initial.expectedDelivery.slice(0, 10) : '',
    color: initial?.color || ''
  })
  const [err, setErr] = useState('')
  const up = (k, v) => setF({ ...f, [k]: v })

  const m = models.find(x => x.id === Number(f.modelId))
  const prov = provinces.find(p => p.code === f.provinceCode) || { registrationRate: 0.12, plateFee: 20000000, name: 'Hà Nội' }
  const price = f.price !== '' ? Number(f.price) : (m?.listPrice || 0)
  const discount = Math.min(Math.max(0, Number(f.discount || 0)), price)
  const finalPrice = Math.max(0, price - discount)
  const extractedVat = Math.round(finalPrice * 0.10 / 1.10)
  const isEv = (m?.fuelType || '').toLowerCase().includes('điện') || (m?.fuelType || '').toLowerCase().includes('bev')
  const regRate = isEv ? 0 : (prov.registrationRate ?? 0.10)
  const regFee = Math.round(price * regRate)
  const plateFee = prov.plateFee ?? 20000000
  const insFee = Math.round(price * 0.014) + 340000 + 1560000 + ((m?.seats || 5) >= 6 ? 873400 : 480700)
  const acc = Math.max(0, Number(f.accessoriesAmount || 0))
  const totalPayable = finalPrice + regFee + plateFee + insFee + acc

  const save = async (e) => {
    e.preventDefault()
    try {
      const payload = {
        leadId: Number(leadId || initial?.leadId),
        modelId: Number(f.modelId),
        provinceCode: f.provinceCode,
        price,
        discount,
        depositAmount: Number(f.depositAmount || 0),
        isPriceVatInclusive: true,
        vatAmount: extractedVat,
        registrationFee: regFee,
        plateFee,
        insuranceAmount: insFee,
        accessoriesAmount: acc,
        paymentMethod: Number(f.paymentMethod),
        bankName: Number(f.paymentMethod) === 2 ? f.bankName : null,
        loanAmount: Number(f.paymentMethod) === 2 ? Number(f.loanAmount || 0) : 0,
        loanTermMonths: Number(f.loanTermMonths || 60),
        annualInterestRate: Number(f.annualInterestRate || 7.9),
        expectedDelivery: f.expectedDelivery || null,
        color: f.color || m?.color || null
      }
      if (isEdit) {
        await api.updateDeal(initial.id, payload)
        onSaved('Đã cập nhật thương vụ.')
      } else {
        await api.createDeal(payload)
        onSaved('Đã tạo báo giá / thương vụ (chuẩn VN 2026).')
      }
    } catch (ex) { setErr(ex.message) }
  }

  return (
    <Modal title={isEdit ? `Sửa thương vụ ${initial.code}` : 'Tạo Báo giá / Thương vụ (Chuẩn VN 2026)'} wide onClose={onClose}>
      {err && <Flash msg={{ ok: false, text: err }} />}
      <form onSubmit={save}>
        <div className="row">
          <Field label="Mẫu xe">
            <select disabled={isEdit} value={f.modelId} onChange={e => up('modelId', e.target.value)}>
              {models.length === 0 && <option value="">-- Chưa có mẫu xe --</option>}
              {models.map(md => <option key={md.id} value={md.id}>{md.name} — {fmtMoney(md.listPrice)}</option>)}
            </select>
          </Field>
          <Field label="Tỉnh/TP đăng ký (LPTB & Biển số)">
            <select value={f.provinceCode} onChange={e => up('provinceCode', e.target.value)}>
              {provinces.length === 0 && <option value="">-- Chưa có tỉnh/TP --</option>}
              {provinces.map(p => <option key={p.code} value={p.code}>{p.name} ({p.feeZone})</option>)}
            </select>
          </Field>
        </div>
        <div className="row">
          <Field label="Giá xe niêm yết (đã gồm VAT)"><input type="number" value={f.price} placeholder={m?.listPrice} onChange={e => up('price', e.target.value)} /></Field>
          <Field label="Chiết khấu"><input type="number" value={f.discount} onChange={e => up('discount', e.target.value)} /></Field>
          <Field label="Đặt cọc"><input type="number" value={f.depositAmount} onChange={e => up('depositAmount', e.target.value)} /></Field>
        </div>
        <div className="row">
          <Field label="Phụ kiện"><input type="number" value={f.accessoriesAmount} onChange={e => up('accessoriesAmount', e.target.value)} /></Field>
          <Field label="Hình thức thanh toán">
            <select value={f.paymentMethod} onChange={e => up('paymentMethod', e.target.value)}>
              {PAYMETHODS.map((s, i) => <option key={i} value={i}>{s}</option>)}
            </select>
          </Field>
          <Field label="Ngày hẹn giao"><input type="date" value={f.expectedDelivery} onChange={e => up('expectedDelivery', e.target.value)} /></Field>
        </div>
        {Number(f.paymentMethod) === 2 && (
          <div className="row">
            <Field label="Ngân hàng vay"><input value={f.bankName} onChange={e => up('bankName', e.target.value)} /></Field>
            <Field label="Số tiền vay"><input type="number" value={f.loanAmount} onChange={e => up('loanAmount', e.target.value)} /></Field>
            <Field label="Kỳ hạn (tháng)"><input type="number" value={f.loanTermMonths} onChange={e => up('loanTermMonths', e.target.value)} /></Field>
          </div>
        )}
        <div className="card" style={{ background: '#f8fafc', marginTop: 12, marginBottom: 0 }}>
          <div className="dl">
            <dt>Giá sau CK (đã gồm VAT)</dt><dd className="right">{fmtMoney(finalPrice)} <span className="muted">(VAT tách ra: {fmtMoney(extractedVat)})</span></dd>
            <dt>Lệ phí trước bạ ({isEv ? '0% BEV' : `${Math.round(regRate * 100)}%`})</dt><dd className="right">{fmtMoney(regFee)}</dd>
            <dt>Phí biển số ({prov.name})</dt><dd className="right">{fmtMoney(plateFee)}</dd>
            <dt>Bảo hiểm + ĐK + ĐB</dt><dd className="right">{fmtMoney(insFee)}</dd>
            <dt>Phụ kiện</dt><dd className="right">{fmtMoney(acc)}</dd>
            <dt style={{ fontWeight: 700 }}>TỔNG LĂN BÁNH</dt><dd className="right" style={{ fontWeight: 700, color: 'var(--brand)' }}>{fmtMoney(totalPayable)}</dd>
          </div>
        </div>
        <div style={{ marginTop: 14 }} className="actions">
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm">{isEdit ? 'Lưu thương vụ' : 'Tạo báo giá'}</button>
        </div>
      </form>
    </Modal>
  )
}
