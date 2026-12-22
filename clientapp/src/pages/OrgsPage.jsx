import React, { useEffect, useState } from 'react'
import { api, fmtDateTime } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import { VinaConsentCheckbox, submitVinaConsent } from '../vinacore-ui/components/VinaConsentCheckbox.jsx'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

const EMPTY_FORM = { name: '', taxCode: '', legalName: '', address: '', network: '', logoUrl: '' }
const consentKey = (s) => `minishowroom_consent_${(s?.email || '').toLowerCase()}`

export default function OrgsPage({ orgVersion, onOrgChanged, notify, session }) {
  const [data, setData] = useState(null)
  const [form, setForm] = useState(EMPTY_FORM)
  const name = form.name
  const setField = (k) => (e) => setForm(f => ({ ...f, [k]: e.target.value }))
  const [editing, setEditing] = useState(null)
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)
  const alreadyConsented = (() => { try { return !!session?.email && localStorage.getItem(consentKey(session)) === '1' } catch { return false } })()
  const [consentTier1, setConsentTier1] = useState(false)
  const [consentTier2, setConsentTier2] = useState(true)
  const [consentErr, setConsentErr] = useState(false)

  const load = () => api.orgs().then(r => setData(r.data)).catch(e => setErr(e.message))
  useEffect(() => { load() }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const items = data?.items || []
    const payload = {
      title: 'Danh sách Tổ chức & Chi nhánh Showroom (nhiều showroom)',
      subtitle: `Showroom đang kích hoạt: ${data?.currentOrgName || '—'} · Tổng ${items.length} showroom`,
      columns: ['ID', 'Tên Showroom', 'MST', 'Pháp nhân', 'Địa chỉ', 'Mạng lưới', 'Ngày tạo', 'Trạng thái'],
      rows: items.map(o => [o.id, o.name, o.taxCode || '', o.legalName || '', o.address || '', o.network || '', fmtDateTime(o.createdAt), o.isCurrent ? 'Đang kích hoạt' : 'Sẵn sàng'])
    }
    return {
      title: payload.title,
      onExportExcel: data ? () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-ToChuc-${today}.xlsx` }) : null,
      onExportPdf: data ? () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-ToChuc-${today}.pdf` }) : null
    }
  }, [data])

  const handleCreate = async (e) => {
    e.preventDefault()
    if (!name.trim()) { setErr('Vui lòng nhập tên showroom / tổ chức.'); return }
    if (!alreadyConsented && !consentTier1) { setConsentErr(true); setErr('Cần tích xác nhận đồng ý Mức 1 (NĐ 13/2023/NĐ-CP) trước khi đăng ký.'); return }
    if (!session?.authenticated || !session?.email) { setErr('Cần đăng nhập SSO để ghi nhận đồng thuận NĐ 13 khi tạo tổ chức.'); return }
    setBusy(true); setErr('')
    try {
      const res = await api.registerOrg({
        name: name.trim(), taxCode: form.taxCode, legalName: form.legalName,
        address: form.address, network: form.network, logoUrl: form.logoUrl
      })
      let consentFailed = ''
      if (!alreadyConsented) {
        try {
          await submitVinaConsent('', {
            userId: String(session.userId || session.email),
            email: session.email,
            fullName: session.name || session.email,
            role: (session.roles && session.roles[0]) || 'QL Showroom',
            systemCode: 'MiniShowroom',
            consentProfileAndLogin: consentTier1,
            consentPreferencesAndAiHistory: consentTier2
          })
          try { localStorage.setItem(consentKey(session), '1') } catch { /* ignore */ }
        } catch (ce) { consentFailed = ce.message || 'Không ghi được đồng thuận NĐ 13.' }
      }
      await api.switchOrg({ apiKey: res.data.apiKey })
      setForm(EMPTY_FORM)
      if (consentFailed) notify(false, `Đã tạo "${res.data.name}" nhưng CHƯA ghi được đồng thuận NĐ 13: ${consentFailed}`)
      else notify(true, `Đã tạo và chuyển sang "${res.data.name}"`)
      onOrgChanged()
    } catch (ex) {
      setErr(ex.message)
    } finally {
      setBusy(false)
    }
  }

  const handleSaveEdit = async (e) => {
    e.preventDefault()
    if (!editing.name?.trim()) { setErr('Vui lòng nhập tên showroom / tổ chức.'); return }
    setBusy(true); setErr('')
    try {
      await api.updateOrg(editing.id, {
        name: editing.name, taxCode: editing.taxCode, legalName: editing.legalName,
        address: editing.address, network: editing.network, logoUrl: editing.logoUrl
      })
      notify(true, 'Đã lưu thông tin tổ chức')
      setEditing(null)
      onOrgChanged()
    } catch (ex) {
      setErr(ex.message)
    } finally {
      setBusy(false)
    }
  }

  const handleSwitch = async (org) => {
    setBusy(true); setErr('')
    try {
      await api.switchOrg({ orgId: org.id })
      notify(true, `Đã chuyển sang showroom: ${org.name}`)
      onOrgChanged()
    } catch (ex) {
      setErr(ex.message)
    } finally {
      setBusy(false)
    }
  }

  const handleReset = async () => {
    setBusy(true); setErr('')
    try {
      await api.resetOrg()
      notify(true, 'Đã quay về Demo Showroom mặc định')
      onOrgChanged()
    } catch (ex) {
      setErr(ex.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <div className="toolbar">
        <h1 style={{ margin: 0 }}>Quản lý Tổ chức / Chi nhánh Showroom (nhiều showroom)</h1>
        <div className="sp" />
        <button className="btn gray sm" disabled={busy} onClick={handleReset}>Về Demo Showroom mặc định</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid-2">
        <div className="card">
          <h2>Tạo Showroom mới</h2>
          <p className="muted" style={{ fontSize: 13 }}>
            Mỗi Showroom có dữ liệu Mẫu xe, Khách hàng, Lịch lái thử, Hợp đồng và PDI tách biệt hoàn toàn theo khóa truy cập riêng của từng showroom.
          </p>
          <form onSubmit={handleCreate}>
            <Field label="Tên Showroom / Đại lý *">
              <input placeholder="VD: Showroom Cầu Giấy 3S" value={form.name} onChange={setField('name')} />
            </Field>
            <Field label="Mã số thuế"><input value={form.taxCode} onChange={setField('taxCode')} /></Field>
            <Field label="Pháp nhân (tên đăng ký kinh doanh)"><input value={form.legalName} onChange={setField('legalName')} /></Field>
            <Field label="Địa chỉ"><input value={form.address} onChange={setField('address')} /></Field>
            <Field label="Mạng lưới / Hệ thống đại lý"><input value={form.network} onChange={setField('network')} /></Field>
            <Field label="Logo (URL ảnh)"><input value={form.logoUrl} onChange={setField('logoUrl')} /></Field>
            {!alreadyConsented && (
            <div style={{ marginTop: 10 }}>
              <VinaConsentCheckbox
                consentProfileAndLogin={consentTier1}
                consentPreferencesAndAiHistory={consentTier2}
                onChangeTier1={(v) => { setConsentTier1(v); if (v) setConsentErr(false) }}
                onChangeTier2={setConsentTier2}
                showError={consentErr}
                disabled={busy}
              />
            </div>
            )}
            <div style={{ marginTop: 12 }}>
              <button className="btn" type="submit" disabled={busy || (!alreadyConsented && !consentTier1)}>+ Tạo &amp; Chuyển sang Showroom mới</button>
            </div>
          </form>
        </div>

        <div className="card">
          <h2>Showroom đang hoạt động</h2>
          {data ? (
            <dl className="dl">
              <dt>Tên hiện tại</dt><dd><strong>{data.currentOrgName}</strong></dd>
              <dt>Mã tổ chức</dt><dd><span className="pill">{data.currentOrgId}</span></dd>
              <dt>Khóa truy cập</dt><dd><code>{data.currentApiKey || '••••••••'}</code></dd>
            </dl>
          ) : <p className="muted">Đang tải…</p>}
        </div>
      </div>

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Tên Showroom</th>
              <th>Khóa truy cập</th>
              <th>Ngày tạo</th>
              <th>Trạng thái</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {(data?.items || []).map(o => (
              <tr key={o.id} onDoubleClick={() => setEditing({ ...o })} style={{ cursor: 'pointer' }} title="Nhấp đúp để xem / sửa chi tiết">
                <td><strong>{o.name}</strong>{o.taxCode ? <div className="muted" style={{ fontSize: 12 }}>MST: {o.taxCode}</div> : null}</td>
                <td><code>{o.apiKey || '••••••••'}</code></td>
                <td>{fmtDateTime(o.createdAt)}</td>
                <td>{o.isCurrent ? <Badge text="Đang chọn" css="success" /> : <Badge text="Sẵn sàng" css="secondary" />}</td>
                <td className="right">
                  <button className="btn gray sm" style={{ marginRight: 6 }} onClick={() => setEditing({ ...o })}>Chi tiết / Sửa</button>
                  <button className="btn sm" disabled={o.isCurrent || busy} onClick={() => handleSwitch(o)}>
                    {o.isCurrent ? 'Đang kích hoạt' : 'Chuyển sang Showroom này'}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {editing && (
        <div role="dialog" aria-modal="true" onClick={() => setEditing(null)}
          style={{ position: 'fixed', inset: 0, zIndex: 1400, background: 'rgba(15,23,42,.5)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 16 }}>
          <form className="card" onClick={e => e.stopPropagation()} onSubmit={handleSaveEdit} style={{ width: 'min(520px,100%)', maxHeight: '90vh', overflow: 'auto' }}>
            <h2>Chi tiết Showroom / Tổ chức</h2>
            {!editing.isCurrent && <p className="muted" style={{ fontSize: 13 }}>Chuyển sang showroom này trước khi chỉnh sửa (bảo vệ dữ liệu thuê bao).</p>}
            <fieldset disabled={!editing.isCurrent || busy} style={{ border: 0, padding: 0, margin: 0 }}>
              <Field label="Tên Showroom *"><input value={editing.name || ''} onChange={e => setEditing(x => ({ ...x, name: e.target.value }))} /></Field>
              <Field label="Mã số thuế"><input value={editing.taxCode || ''} onChange={e => setEditing(x => ({ ...x, taxCode: e.target.value }))} /></Field>
              <Field label="Pháp nhân"><input value={editing.legalName || ''} onChange={e => setEditing(x => ({ ...x, legalName: e.target.value }))} /></Field>
              <Field label="Địa chỉ"><input value={editing.address || ''} onChange={e => setEditing(x => ({ ...x, address: e.target.value }))} /></Field>
              <Field label="Mạng lưới"><input value={editing.network || ''} onChange={e => setEditing(x => ({ ...x, network: e.target.value }))} /></Field>
              <Field label="Logo (URL ảnh)"><input value={editing.logoUrl || ''} onChange={e => setEditing(x => ({ ...x, logoUrl: e.target.value }))} /></Field>
            </fieldset>
            <div style={{ marginTop: 12, display: 'flex', gap: 8 }}>
              <button className="btn" type="submit" disabled={!editing.isCurrent || busy}>Lưu</button>
              <button className="btn gray" type="button" onClick={() => setEditing(null)}>Đóng</button>
            </div>
          </form>
        </div>
      )}
    </>
  )
}
