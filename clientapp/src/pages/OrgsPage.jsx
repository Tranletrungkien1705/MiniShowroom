import React, { useEffect, useState } from 'react'
import { api, fmtDateTime } from '../api'
import { Badge, Field, Flash } from '../components/Common'
import { VinaConsentCheckbox, submitVinaConsent } from '../vinacore-ui/components/VinaConsentCheckbox.jsx'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'

export default function OrgsPage({ orgVersion, onOrgChanged, notify }) {
  const [data, setData] = useState(null)
  const [name, setName] = useState('')
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)
  const [consentTier1, setConsentTier1] = useState(false)
  const [consentTier2, setConsentTier2] = useState(true)
  const [consentErr, setConsentErr] = useState(false)

  const load = () => api.orgs().then(r => setData(r.data)).catch(e => setErr(e.message))
  useEffect(() => { load() }, [orgVersion])

  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const items = data?.items || []
    const payload = {
      title: 'Danh sách Tổ chức & Chi nhánh Showroom (Multi-Tenant)',
      subtitle: `Showroom đang kích hoạt: ${data?.currentOrgName || '—'} · Tổng ${items.length} showroom`,
      columns: ['ID', 'Tên Showroom', 'API Key', 'Ngày tạo', 'Trạng thái'],
      rows: items.map(o => [o.id, o.name, o.apiKey, fmtDateTime(o.createdAt), o.isCurrent ? 'Đang kích hoạt' : 'Sẵn sàng'])
    }
    return {
      title: payload.title,
      onExportExcel: data ? () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-Tenants-${today}.xlsx` }) : null,
      onExportPdf: data ? () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-Tenants-${today}.pdf` }) : null
    }
  }, [data])

  const handleCreate = async (e) => {
    e.preventDefault()
    if (!name.trim()) { setErr('Vui lòng nhập tên showroom / tổ chức.'); return }
    if (!consentTier1) { setConsentErr(true); setErr('Cần tích xác nhận đồng ý Mức 1 (NĐ 13/2023/NĐ-CP) trước khi đăng ký.'); return }
    setBusy(true); setErr('')
    try {
      const res = await api.registerOrg(name.trim())
      await submitVinaConsent('', {
        userId: String(res.data.orgId || name.trim()),
        email: `${name.trim().toLowerCase().replace(/[^a-z0-9]/g, '') || 'showroom'}@minishowroom.vn`,
        fullName: name.trim(),
        role: 'QL Showroom',
        systemCode: 'MiniShowroom',
        consentProfileAndLogin: consentTier1,
        consentPreferencesAndAiHistory: consentTier2
      }).catch(() => {})
      await api.switchOrg(res.data.apiKey)
      setName('')
      notify(true, `Đã tạo và chuyển sang "${res.data.name}"`)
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
      await api.switchOrg(org.apiKey)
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
        <h1 style={{ margin: 0 }}>Quản lý Tổ chức / Chi nhánh Showroom (Multi-Tenant)</h1>
        <div className="sp" />
        <button className="btn gray sm" disabled={busy} onClick={handleReset}>Về Demo Showroom mặc định</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="grid-2">
        <div className="card">
          <h2>Tạo Showroom / Tenant mới</h2>
          <p className="muted" style={{ fontSize: 13 }}>
            Mỗi Showroom có dữ liệu Mẫu xe, Khách hàng, Lịch lái thử, Hợp đồng và PDI tách biệt hoàn toàn theo khóa thuê bao (`org_key` / `X-Api-Key`).
          </p>
          <form onSubmit={handleCreate}>
            <Field label="Tên Showroom / Đại lý *">
              <input placeholder="VD: Showroom Cầu Giấy 3S" value={name} onChange={e => setName(e.target.value)} />
            </Field>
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
            <div style={{ marginTop: 12 }}>
              <button className="btn" type="submit" disabled={busy || !consentTier1}>+ Tạo &amp; Chuyển sang Showroom mới</button>
            </div>
          </form>
        </div>

        <div className="card">
          <h2>Showroom đang hoạt động</h2>
          {data ? (
            <dl className="dl">
              <dt>Tên hiện tại</dt><dd><strong>{data.currentOrgName}</strong></dd>
              <dt>Org ID</dt><dd><span className="pill">{data.currentOrgId}</span></dd>
              <dt>API Key</dt><dd><code>{data.currentApiKey}</code></dd>
            </dl>
          ) : <p className="muted">Đang tải…</p>}
        </div>
      </div>

      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Tên Showroom</th>
              <th>API Key</th>
              <th>Ngày tạo</th>
              <th>Trạng thái</th>
              <th className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody>
            {(data?.items || []).map(o => (
              <tr key={o.id}>
                <td><strong>{o.name}</strong></td>
                <td><code>{o.apiKey}</code></td>
                <td>{fmtDateTime(o.createdAt)}</td>
                <td>{o.isCurrent ? <Badge text="Đang chọn" css="success" /> : <Badge text="Sẵn sàng" css="secondary" />}</td>
                <td className="right">
                  <button className="btn sm" disabled={o.isCurrent || busy} onClick={() => handleSwitch(o)}>
                    {o.isCurrent ? 'Đang kích hoạt' : 'Chuyển sang Showroom này'}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
