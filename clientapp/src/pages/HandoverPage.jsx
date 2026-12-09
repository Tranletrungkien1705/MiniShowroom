import React, { useEffect, useState } from 'react'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Field, Flash, Modal } from '../components/Common'
import CrossAppDiagram from '../components/CrossAppDiagram'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function HandoverPage({ orgVersion, notify }) {
  const [pipeline, setPipeline] = useState([])
  const [selectedDealId, setSelectedDealId] = useState(null)
  const [hc, setHc] = useState(null)
  const [xmlModal, setXmlModal] = useState(false)
  const [swapOpen, setSwapOpen] = useState(false)
  const [availVins, setAvailVins] = useState([])
  const [swapForm, setSwapForm] = useState({ newVin: '', reason: '' })
  const [accessories, setAccessories] = useState([])
  const [err, setErr] = useState('')
  const [saving, setSaving] = useState(false)

  const loadPipeline = async (preferDealId = null) => {
    try {
      const r = await api.handovers()
      const items = r.data || []
      setPipeline(items)
      const qDeal = new URLSearchParams(window.location.hash.split('?')[1] || '').get('dealId')
      const targetId = preferDealId || (qDeal ? Number(qDeal) : null) || selectedDealId || items[0]?.dealId
      if (targetId) loadDetail(targetId)
    } catch (e) { setErr(e.message) }
  }

  const loadDetail = async (dealId) => {
    setSelectedDealId(dealId)
    setErr('')
    try {
      const r = await api.getHandover(dealId)
      setHc(r.data)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => {
    loadPipeline()
    api.mastersList('accessories', { page: 1, pageSize: 30 }).then(r => setAccessories(r.data?.items || [])).catch(() => {})
  }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    if (hc) {
      const payload = {
        title: `Biên bản Kiểm tra PDI & Bàn giao xe ${hc.deal.code}`,
        subtitle: `Khách hàng: ${hc.deal.buyerName} · Xe: ${hc.deal.modelName} · VIN: ${hc.deal.vin || 'Chưa gán'} · PDI ${hc.pdiPassedCount}/${hc.pdiTotalCount}`,
        columns: ['Mã hạng mục', 'Nhóm kiểm tra', 'Nội dung PDI 3S', 'Kết quả', 'Ghi chú KTV'],
        rows: (hc.pdiItems || []).map(it => [it.code, it.group, it.title, it.checked ? 'Đạt chuẩn 3S' : 'Chưa đạt', it.note || ''])
      }
      return {
        title: payload.title,
        onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-PDI-${hc.deal.code}-${today}.xlsx` }),
        onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-PDI-${hc.deal.code}-${today}.pdf` })
      }
    }
    const payload = {
      title: 'Tiến độ Kiểm tra PDI & Bàn giao xe Showroom',
      subtitle: `Tổng ${pipeline.length} hồ sơ chờ bàn giao`,
      columns: ['Mã Deal', 'Khách hàng', 'Mẫu xe', 'Trạng thái', 'PDI Đạt'],
      rows: pipeline.map(p => [p.dealCode, p.customerName, p.modelName, p.statusText, `${p.pdiPassedCount}/${p.pdiTotalCount}`])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-BanGiaoPDI-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-BanGiaoPDI-${today}.pdf` })
    }
  }, [hc, pipeline])

  const openSwapVin = async () => {
    if (!hc) return
    try {
      const r = await api.availableVehicles(hc.deal.modelId)
      const list = r.data || []
      setAvailVins(list)
      setSwapForm({ newVin: list[0]?.vin || '', reason: 'Đổi xe theo màu / tồn kho sẵn PDI' })
      setSwapOpen(true)
    } catch (e) { notify(false, e.message) }
  }

  const submitSwapVin = async (e) => {
    e.preventDefault()
    if (!hc) return
    try {
      const res = await api.swapDealVin(hc.dealId, swapForm.newVin, swapForm.reason, 'Kỹ thuật Showroom')
      notify(true, res.data.msg)
      setSwapOpen(false)
      loadDetail(hc.dealId)
      loadPipeline(hc.dealId)
    } catch (ex) { notify(false, ex.message) }
  }

  const updateField = (k, v) => setHc(prev => ({ ...prev, [k]: v }))
  const togglePdi = (idx) => {
    setHc(prev => {
      const next = prev.pdiItems.map((item, i) => i === idx ? { ...item, checked: !item.checked } : item)
      return { ...prev, pdiItems: next, pdiPassedCount: next.filter(x => x.checked).length }
    })
  }
  const checkAllPdi = (checked) => {
    setHc(prev => {
      const next = prev.pdiItems.map(item => ({ ...item, checked, note: checked ? (item.note || 'Đạt chuẩn 3S') : item.note }))
      return { ...prev, pdiItems: next, pdiPassedCount: checked ? next.length : 0 }
    })
  }

  const saveChecklist = async () => {
    if (!hc) return
    setSaving(true)
    try {
      const r = await api.saveHandover(hc.dealId, {
        vinVerified: hc.vinVerified,
        engineNoVerified: hc.engineNoVerified,
        chassisNoVerified: hc.chassisNoVerified,
        pdiItems: hc.pdiItems,
        pdiInspector: hc.pdiInspector,
        depositCleared: hc.depositCleared,
        bankDisbursementCleared: hc.bankDisbursementCleared,
        einvoiceNo: hc.einvoiceNo,
        einvoiceIssued: hc.einvoiceIssued,
        accessoriesVerified: hc.accessoriesVerified,
        accessoriesNote: hc.accessoriesNote,
        customerSignOffName: hc.customerSignOffName,
        handoverNotes: hc.handoverNotes
      })
      setHc(r.data.handover)
      notify(true, r.data.msg)
      loadPipeline(hc.dealId)
    } catch (e) { notify(false, e.message) }
    finally { setSaving(false) }
  }

  const completeDelivery = async () => {
    if (!hc) return
    setSaving(true)
    try {
      await saveChecklist()
      const r = await api.completeHandover(hc.dealId)
      notify(true, r.data.msg)
      loadDetail(hc.dealId)
      loadPipeline(hc.dealId)
    } catch (e) { notify(false, e.message) }
    finally { setSaving(false) }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Kiểm tra PDI &amp; Bàn giao xe (Handover Checklist)</h1>
        <div className="sp" />
        <select style={{ maxWidth: 320 }} value={selectedDealId || ''} onChange={e => loadDetail(Number(e.target.value))}>
          {pipeline.map(p => (
            <option key={p.dealId} value={p.dealId}>
              {p.dealCode} — {p.customerName} ({p.modelName}) [{p.statusText} · PDI {p.pdiPassedCount}/{p.pdiTotalCount}]
            </option>
          ))}
        </select>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      {hc && (
        <>
          <div className="card">
            <div className="row" style={{ marginBottom: 10 }}>
              <div style={{ flex: 1 }}>
                <h2 style={{ margin: 0 }}>
                  Hồ sơ Giao xe {hc.deal.code} — {hc.deal.buyerName} ({hc.deal.modelName})
                </h2>
                <div className="muted" style={{ fontSize: 12.5 }}>
                  VIN: <strong>{hc.deal.vin || 'Chưa gán VIN'}</strong> · Đã cọc: <strong>{fmtMoney(hc.deal.depositAmount)}</strong> ·
                  Còn lại: <strong>{fmtMoney(hc.deal.remaining)}</strong> · Cập nhật: {fmtDateTime(hc.updatedAt)}
                </div>
              </div>
              {hc.deal.status !== 2 && (
                <button type="button" className="btn xs ghost" onClick={openSwapVin}>Đổi VIN xe</button>
              )}
              <Badge text={hc.deal.statusText} css={hc.deal.statusCss} />
              <Badge text={`PDI ${hc.pdiPassedCount}/${hc.pdiTotalCount}`} css={hc.pdiPassedCount === hc.pdiTotalCount ? 'success' : 'warning'} />
            </div>

            {!hc.isReady && hc.blockingReasons?.length > 0 && (
              <div className="flash err" style={{ marginBottom: 12 }}>
                <strong>Cổng chặn giao xe (Guard):</strong> {hc.blockingReasons.join(' · ')}
              </div>
            )}

            <div className="grid-3">
              <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
                <h3>1. Xác minh Định danh xe</h3>
                <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                  <input type="checkbox" checked={hc.vinVerified} onChange={e => updateField('vinVerified', e.target.checked)} />
                  Khớp số VIN ({hc.deal.vin || 'Chưa có'})
                </label>
                <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                  <input type="checkbox" checked={hc.engineNoVerified} onChange={e => updateField('engineNoVerified', e.target.checked)} />
                  Khớp số máy ({hc.deal.engineNo || '—'})
                </label>
                <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                  <input type="checkbox" checked={hc.chassisNoVerified} onChange={e => updateField('chassisNoVerified', e.target.checked)} />
                  Khớp số khung ({hc.deal.chassisNo || '—'})
                </label>
              </div>

              <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
                <h3>2. Tài chính &amp; Hóa đơn ĐT TT78</h3>
                <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                  <input type="checkbox" checked={hc.depositCleared} onChange={e => updateField('depositCleared', e.target.checked)} />
                  Đã thu đủ cọc / tiền đối ứng
                </label>
                <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                  <input type="checkbox" checked={hc.bankDisbursementCleared} onChange={e => updateField('bankDisbursementCleared', e.target.checked)} />
                  {hc.deal.paymentMethod === 2 ? `Đã có bảo lãnh NH (${hc.deal.bankName})` : 'Thanh toán trực tiếp (Không vay NH)'}
                </label>
                <div className="row" style={{ marginTop: 6 }}>
                  <label style={{ display: 'flex', gap: 6, alignItems: 'center', margin: 0, flex: 'none' }}>
                    <input type="checkbox" checked={hc.einvoiceIssued} onChange={e => updateField('einvoiceIssued', e.target.checked)} />
                    Đã phát hành HĐĐT TT78
                  </label>
                  <input style={{ flex: 1 }} placeholder="Số HĐĐT" value={hc.einvoiceNo || ''} onChange={e => updateField('einvoiceNo', e.target.value)} />
                  <button type="button" className="btn ghost xs" style={{ flex: 'none' }} onClick={() => setXmlModal(true)}>Xem XML TT78</button>
                </div>
              </div>

              <div className="card" style={{ marginBottom: 0, background: '#f8fafc' }}>
                <h3>3. Phụ kiện &amp; Khách ký nhận</h3>
                <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
                  <input type="checkbox" checked={hc.accessoriesVerified} onChange={e => updateField('accessoriesVerified', e.target.checked)} />
                  Đã kiểm đếm đủ phụ kiện &amp; quà tặng
                </label>
                <Field label="KTV trưởng kiểm định PDI">
                  <input value={hc.pdiInspector || ''} onChange={e => updateField('pdiInspector', e.target.value)} placeholder="VD: KTV Trưởng Hùng" />
                </Field>
                <Field label="Khách hàng ký nhận bàn giao *">
                  <input value={hc.customerSignOffName || ''} onChange={e => updateField('customerSignOffName', e.target.value)} placeholder={hc.deal.buyerName || ''} />
                </Field>
              </div>
            </div>

            <div className="row" style={{ marginTop: 14, marginBottom: 8 }}>
              <h3 style={{ margin: 0, flex: 1 }}>4. Danh sách 12 hạng mục Kiểm tra Kỹ thuật Trước giao (PDI)</h3>
              <button className="btn ghost xs" style={{ flex: 'none' }} onClick={() => checkAllPdi(true)}>Đạt tất cả 12/12 PDI</button>
              <button className="btn gray xs" style={{ flex: 'none' }} onClick={() => checkAllPdi(false)}>Bỏ chọn tất cả</button>
            </div>

            <div className="check-grid">
              {(hc.pdiItems || []).map((item, idx) => (
                <div key={item.code} className={`check-item ${item.checked ? 'checked' : ''}`} style={{ cursor: 'pointer' }} onClick={() => togglePdi(idx)}>
                  <input type="checkbox" checked={item.checked} onChange={() => {}} />
                  <div style={{ flex: 1 }}>
                    <div><strong>{item.code} · {item.group}:</strong> {item.title}</div>
                    {item.note && <div className="muted" style={{ fontSize: 11.5 }}>{item.note}</div>}
                  </div>
                </div>
              ))}
            </div>

            <div className="row" style={{ marginTop: 12 }}>
              <Field label="Chi tiết phụ kiện bàn giao">
                <input value={hc.accessoriesNote || ''} onChange={e => updateField('accessoriesNote', e.target.value)} placeholder="Thảm sàn 6D, phim cách nhiệt, camera hành trình..." />
              </Field>
              <Field label="Thêm nhanh Gói Phụ kiện 3S">
                <select value="" onChange={e => {
                  const pkg = accessories.find(a => a.packageCode === e.target.value)
                  if (!pkg) return
                  const next = [hc.accessoriesNote, `${pkg.packageName} (${fmtMoney(pkg.retailPrice)})`].filter(Boolean).join(' · ')
                  updateField('accessoriesNote', next)
                }}>
                  <option value="">-- Chọn Gói phụ kiện 3S để lắp --</option>
                  {accessories.map(a => <option key={a.id} value={a.packageCode}>{a.packageCode} — {a.packageName} ({fmtMoney(a.retailPrice)})</option>)}
                </select>
              </Field>
              <Field label="Ghi chú biên bản bàn giao">
                <input value={hc.handoverNotes || ''} onChange={e => updateField('handoverNotes', e.target.value)} />
              </Field>
            </div>

            <div className="actions" style={{ marginTop: 14 }}>
              <button className="btn ghost sm" disabled={saving} onClick={saveChecklist}>Lưu nháp Checklist PDI</button>
              {hc.deal.status !== 2 && (
                <button className="btn sm" disabled={saving || hc.deal.status !== 1} onClick={completeDelivery}>
                  Xác nhận Hoàn tất Giao xe &amp; Kích hoạt Fleet
                </button>
              )}
            </div>
          </div>

          <CrossAppDiagram integrations={hc.integrations} deal={hc.deal} />
        </>
      )}

      {xmlModal && hc && (
        <Modal title={`Preview Hóa đơn điện tử XML TT78 2.1.0 (${hc.einvoiceNo || hc.deal.code})`} wide onClose={() => setXmlModal(false)}>
          <pre className="xml-box">{hc.einvoiceXmlPreview || 'Chưa sinh XML'}</pre>
        </Modal>
      )}

      {swapOpen && hc && (
        <Modal title={`Đổi VIN Nhanh cho Thương vụ ${hc.deal.code}`} onClose={() => setSwapOpen(false)}>
          <form onSubmit={submitSwapVin}>
            <div className="muted" style={{ marginBottom: 10 }}>
              VIN hiện tại: <strong>{hc.deal.vin || 'Chưa gán'}</strong> · Sau khi đổi VIN, hệ thống tự reset xác minh VIN/Số máy để KTV kiểm tra lại.
            </div>
            <Field label={`Chọn VIN sẵn trong kho (${availVins.length} xe)`}>
              <select value={swapForm.newVin} onChange={e => setSwapForm({ ...swapForm, newVin: e.target.value })}>
                <option value="">-- Nhập tay hoặc chọn VIN --</option>
                {availVins.map(v => (
                  <option key={v.id} value={v.vin}>{v.vin} · {v.modelName} ({v.exteriorColor}) — {v.warehouseZone}</option>
                ))}
              </select>
            </Field>
            <Field label="Số VIN mới *">
              <input required value={swapForm.newVin} onChange={e => setSwapForm({ ...swapForm, newVin: e.target.value })} />
            </Field>
            <Field label="Lý do đổi VIN *">
              <input required value={swapForm.reason} onChange={e => setSwapForm({ ...swapForm, reason: e.target.value })} />
            </Field>
            <div className="row end" style={{ marginTop: 12 }}>
              <button type="button" className="btn ghost" onClick={() => setSwapOpen(false)}>Hủy</button>
              <button type="submit" className="btn">Xác nhận Đổi VIN</button>
            </div>
          </form>
        </Modal>
      )}
    </>
  )
}
