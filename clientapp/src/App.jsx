import React, { useEffect, useState } from 'react'
import { Routes, Route, NavLink, Link, Outlet, useNavigate } from 'react-router-dom'
import { api, setClientApiKey } from './api'
import { Flash, Toast } from './components/Common'
import DashboardPage from './pages/DashboardPage'
import LeadsPage from './pages/LeadsPage'
import LeadDetailPage from './pages/LeadDetailPage'
import TestDrivesPage from './pages/TestDrivesPage'
import DealsPage from './pages/DealsPage'
import ModelsPage from './pages/ModelsPage'
import CalculatorPage from './pages/CalculatorPage'
import HandoverPage from './pages/HandoverPage'
import ReportsPage from './pages/ReportsPage'
import OrgsPage from './pages/OrgsPage'

function Layout({ orgState, orgVersion, onOrgChanged, toast, notify }) {
  const [busyXlsx, setBusyXlsx] = useState(false)
  const [busyPdf, setBusyPdf] = useState(false)
  const [err, setErr] = useState('')
  const navigate = useNavigate()

  const handleExportExcel = async () => {
    setBusyXlsx(true); setErr('')
    try { await api.exportExcel() }
    catch (e) { setErr(e.message); notify(false, e.message) }
    finally { setBusyXlsx(false) }
  }

  const handleExportPdf = async () => {
    setBusyPdf(true); setErr('')
    try { await api.exportPdf() }
    catch (e) { setErr(e.message); notify(false, e.message) }
    finally { setBusyPdf(false) }
  }

  const handleQuickOrgSwitch = async (apiKey) => {
    if (apiKey === '__manage__') {
      navigate('/orgs')
      return
    }
    try {
      const res = await api.switchOrg(apiKey)
      notify(true, `Đã chuyển Showroom: ${res.data.name}`)
      onOrgChanged()
    } catch (e) { notify(false, e.message) }
  }

  return (
    <>
      <header className="nav">
        <Link to="/" className="brand" style={{ textDecoration: 'none' }}>
          <span>MiniShowroom</span>
        </Link>

        <nav className="nav-links" aria-label="Menu chính">
          <NavLink to="/" end>Tổng quan</NavLink>
          <NavLink to="/leads">Khách hàng</NavLink>
          <NavLink to="/test-drives">Lái thử</NavLink>
          <NavLink to="/deals">Thương vụ</NavLink>
          <NavLink to="/models">Mẫu xe</NavLink>
          <NavLink to="/calculator">Tính trả góp</NavLink>
          <NavLink to="/handover">Giao xe PDI</NavLink>
          <NavLink to="/reports">Báo cáo BI</NavLink>
          <NavLink to="/orgs">Showroom</NavLink>
        </nav>

        <div className="sp" />

        <div className="nav-org">
          <select
            aria-label="Chuyển Showroom"
            value={orgState?.currentApiKey || ''}
            onChange={e => handleQuickOrgSwitch(e.target.value)}
          >
            {(orgState?.items || []).map(o => (
              <option key={o.id} value={o.apiKey}>{o.name}</option>
            ))}
            <option value="__manage__">+ Quản lý Showroom…</option>
          </select>
        </div>

        <div className="nav-exports">
          <button className="btn sm nav-export" disabled={busyXlsx} onClick={handleExportExcel}>
            {busyXlsx ? 'Đang xuất…' : 'Xuất Excel (.xlsx)'}
          </button>
          <button className="btn sm nav-export-pdf" disabled={busyPdf} onClick={handleExportPdf}>
            {busyPdf ? 'Đang tạo PDF…' : 'In / Tải PDF'}
          </button>
        </div>
      </header>

      <main className="wrap">
        {err && <Flash msg={{ ok: false, text: err }} />}
        <Outlet />
      </main>
      <Toast toast={toast} />
    </>
  )
}

export default function App() {
  const [orgVersion, setOrgVersion] = useState(0)
  const [orgState, setOrgState] = useState(null)
  const [toast, setToast] = useState(null)

  const notify = (ok, text) => {
    setToast({ ok, text })
    setTimeout(() => setToast(null), 3200)
  }

  const refreshOrgs = () => {
    api.orgs().then(r => {
      setOrgState(r.data)
      if (r.data?.currentApiKey) setClientApiKey(r.data.currentApiKey)
    }).catch(() => {})
  }

  useEffect(() => { refreshOrgs() }, [orgVersion])

  const onOrgChanged = () => setOrgVersion(v => v + 1)

  return (
    <Routes>
      <Route path="/" element={<Layout orgState={orgState} orgVersion={orgVersion} onOrgChanged={onOrgChanged} toast={toast} notify={notify} />}>
        <Route index element={<DashboardPage orgVersion={orgVersion} />} />
        <Route path="leads" element={<LeadsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="leads/:id" element={<LeadDetailPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="test-drives" element={<TestDrivesPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="deals" element={<DealsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="models" element={<ModelsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="calculator" element={<CalculatorPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="handover" element={<HandoverPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="reports" element={<ReportsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="orgs" element={<OrgsPage orgVersion={orgVersion} onOrgChanged={onOrgChanged} notify={notify} />} />
      </Route>
    </Routes>
  )
}
