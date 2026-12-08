import React, { useEffect, useMemo, useState } from 'react'
import { Routes, Route, NavLink, Link, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api, setClientApiKey } from './api'
import { Flash, Toast } from './components/Common'
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer.jsx'
import { VinaConsentCheckbox, submitVinaConsent } from './vinacore-ui/components/VinaConsentCheckbox.jsx'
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
import MasterDataPage from './pages/MasterDataPage'
import QuotationsPage from './pages/QuotationsPage'
import PaymentsPage from './pages/PaymentsPage'
import LoansPage from './pages/LoansPage'
import SystemIntegrationsPage from './pages/SystemIntegrationsPage'
import AuditLogsPage from './pages/AuditLogsPage'

const NAV_ITEMS = [
  { path: '/', label: 'Tổng quan Showroom', group: 'Tổng quan & BI' },
  { path: '/reports', label: 'Báo cáo Enterprise BI (10)', group: 'Tổng quan & BI' },

  { path: '/leads', label: 'Khách hàng (Lead)', group: 'Phễu & Bán hàng' },
  { path: '/test-drives', label: 'Lịch Lái thử', group: 'Phễu & Bán hàng' },
  { path: '/quotations', label: 'Báo giá & Duyệt CK', group: 'Phễu & Bán hàng' },
  { path: '/deals', label: 'Thương vụ & HĐMB', group: 'Phễu & Bán hàng' },

  { path: '/payments', label: 'Phiếu thu & Đối soát', group: 'Tài chính & Bàn giao' },
  { path: '/loans', label: 'Hồ sơ Vay Ngân hàng', group: 'Tài chính & Bàn giao' },
  { path: '/handover', label: 'Kiểm tra PDI & Giao xe', group: 'Tài chính & Bàn giao' },
  { path: '/calculator', label: 'Tính Lăn bánh & Trả góp', group: 'Tài chính & Bàn giao' },

  { path: '/models', label: 'Mẫu xe & Thông số', group: 'Danh mục Master (12)' },
  { path: '/masters/vehicles', label: 'Kho xe Thực tế (VIN)', group: 'Danh mục Master (12)' },
  { path: '/masters/branches', label: 'Chi nhánh Showroom', group: 'Danh mục Master (12)' },
  { path: '/masters/consultants', label: 'Tư vấn Bán hàng', group: 'Danh mục Master (12)' },
  { path: '/masters/demo-vehicles', label: 'Đội xe Lái thử (Demo)', group: 'Danh mục Master (12)' },
  { path: '/masters/customers', label: 'Khách hàng Master', group: 'Danh mục Master (12)' },
  { path: '/masters/tax-rules', label: 'Biểu thuế LPTB & Biển số', group: 'Danh mục Master (12)' },
  { path: '/masters/accessories', label: 'Gói Phụ kiện 3S', group: 'Danh mục Master (12)' },
  { path: '/masters/promotions', label: 'Khuyến mãi & Ngân sách', group: 'Danh mục Master (12)' },
  { path: '/masters/banks', label: 'Ngân hàng Đối tác', group: 'Danh mục Master (12)' },
  { path: '/masters/reason-codes', label: 'Mã Lý do Mất khách/Hủy', group: 'Danh mục Master (12)' },
  { path: '/masters/trade-ins', label: 'Thẩm định Xe cũ (Trade-in)', group: 'Danh mục Master (12)' },

  { path: '/orgs', label: 'Quản lý Showroom (Tenant)', group: 'Hệ thống & Tuân thủ' },
  { path: '/system/integrations', label: 'Outbox Tích hợp Fleet', group: 'Hệ thống & Tuân thủ' },
  { path: '/system/audit', label: 'Nhật ký Kiểm toán', group: 'Hệ thống & Tuân thủ' }
]

const TOP_TABS = [
  { path: '/', label: 'Tổng quan & BI' },
  { path: '/leads', label: 'Phễu & Bán hàng' },
  { path: '/handover', label: 'Tài chính & Giao xe' },
  { path: '/masters/vehicles', label: 'Master Data (12)' }
]

function Layout({ orgState, onOrgChanged, toast, notify }) {
  const [busyXlsx, setBusyXlsx] = useState(false)
  const [busyPdf, setBusyPdf] = useState(false)
  const [collapsed, setCollapsed] = useState(false)
  const [mobileOpen, setMobileOpen] = useState(false)
  const [navSearch, setNavSearch] = useState('')
  const [err, setErr] = useState('')
  const [consentOpen, setConsentOpen] = useState(false)
  const [cEmail, setCEmail] = useState('tvbh@showroom.vn')
  const [cName, setCName] = useState('Nhân viên Showroom')
  const [cTier1, setCTier1] = useState(false)
  const [cTier2, setCTier2] = useState(true)
  const [cBusy, setCBusy] = useState(false)
  const navigate = useNavigate()
  const location = useLocation()

  useEffect(() => { setMobileOpen(false) }, [location.pathname])
  useEffect(() => {
    const onKey = (e) => { if (e.key === 'Escape') setMobileOpen(false) }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  const currentItem = NAV_ITEMS.find(n => n.path === location.pathname) || NAV_ITEMS[0]

  const groupedNav = useMemo(() => {
    const kw = navSearch.trim().toLowerCase()
    const filtered = kw
      ? NAV_ITEMS.filter(i => i.label.toLowerCase().includes(kw) || i.group.toLowerCase().includes(kw))
      : NAV_ITEMS
    const groups = []
    for (const item of filtered) {
      let g = groups.find(x => x.group === item.group)
      if (!g) { g = { group: item.group, items: [] }; groups.push(g) }
      g.items.push(item)
    }
    return groups
  }, [navSearch])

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
    if (apiKey === '__manage__') { navigate('/orgs'); return }
    try {
      const res = await api.switchOrg(apiKey)
      notify(true, `Đã chuyển Showroom: ${res.data.name}`)
      onOrgChanged()
    } catch (e) { notify(false, e.message) }
  }

  return (
    <div className="sr-shell">
      <header className="nav">
        <div className="nav-left">
          <button type="button" className="nav-mobile-toggle" onClick={() => setMobileOpen(v => !v)} aria-label="Mở menu điều hướng">
            {mobileOpen ? '✕' : '☰'}
          </button>
          <Link to="/" className="brand" style={{ textDecoration: 'none' }}>
            <span className="brand-badge">SR</span>
            <span>MiniShowroom</span>
          </Link>
        </div>

        <nav className="nav-links" aria-label="Nhóm nghiệp vụ chính">
          {TOP_TABS.map(t => (
            <NavLink key={t.path} to={t.path} className={() => {
              const p = location.pathname
              const active =
                (t.path === '/' && (p === '/' || p === '/reports')) ||
                (t.path === '/leads' && ['/leads', '/test-drives', '/quotations', '/deals'].some(x => p.startsWith(x))) ||
                (t.path === '/handover' && ['/payments', '/loans', '/handover', '/calculator'].some(x => p.startsWith(x))) ||
                (t.path === '/masters/vehicles' && (p.startsWith('/masters') || p === '/models'))
              return active ? 'active' : ''
            }}>
              {t.label}
            </NavLink>
          ))}
        </nav>

        <div className="nav-right">
          <div className="nav-org">
            <select aria-label="Chuyển Showroom" value={orgState?.currentApiKey || ''} onChange={e => handleQuickOrgSwitch(e.target.value)}>
              {(orgState?.items || []).map(o => <option key={o.id} value={o.apiKey}>{o.name}</option>)}
              <option value="__manage__">+ Quản lý Showroom…</option>
            </select>
          </div>
          <div className="nav-exports">
            <button type="button" className="btn sm nav-export" disabled={busyXlsx} onClick={handleExportExcel}>
              {busyXlsx ? 'Đang xuất…' : 'Xuất Excel (.xlsx)'}
            </button>
            <button type="button" className="btn sm nav-export-pdf" disabled={busyPdf} onClick={handleExportPdf}>
              {busyPdf ? 'Đang tạo PDF…' : 'In / Tải PDF'}
            </button>
            <button type="button" className="btn sm ghost" style={{ background: 'rgba(255,255,255,0.14)', color: '#fff', borderColor: 'rgba(255,255,255,0.28)' }} onClick={() => setConsentOpen(true)}>
              NĐ 13/2023
            </button>
          </div>
        </div>
      </header>

      <div className="sr-body">
        {mobileOpen && <div className="sr-backdrop" onClick={() => setMobileOpen(false)} />}
        <aside className={`sr-sidebar ${collapsed ? 'collapsed' : ''} ${mobileOpen ? 'mobile-open' : ''}`}>
          <div className="sr-sidebar-head">
            <span className="sr-sidebar-title">Điều hướng Showroom 3S</span>
            <button type="button" className="sr-collapse-btn" onClick={() => setCollapsed(v => !v)} title="Thu gọn / Mở rộng">⇄</button>
            <button type="button" className="btn xs gray sr-mobile-only" onClick={() => setMobileOpen(false)}>Đóng</button>
          </div>

          <div className="sr-sidebar-search">
            <input placeholder="Lọc chức năng / Master…" value={navSearch} onChange={e => setNavSearch(e.target.value)} />
          </div>

          <div className="sr-subnav">
            {groupedNav.map(grp => (
              <div key={grp.group}>
                <div className="sr-nav-group">{grp.group}</div>
                {grp.items.map(item => (
                  <NavLink key={item.path} to={item.path} end={item.path === '/'} className={({ isActive }) => `sr-sublink ${isActive ? 'active' : ''}`} title={item.label}>
                    <span className="sr-sublink-dot" />
                    <span>{item.label}</span>
                  </NavLink>
                ))}
              </div>
            ))}
          </div>
        </aside>

        <div className="sr-main">
          <div className="sr-subbar">
            <div className="sr-breadcrumb">
              <span>{currentItem.group}</span>
              <span>/</span>
              <strong>{currentItem.label}</strong>
            </div>
            <div className="actions">
              <Link className="btn xs ghost" to="/reports">10 Góc nhìn BI</Link>
              <Link className="btn xs ghost" to="/handover">XML TT78 &amp; PDI</Link>
              <Link className="btn xs ghost" to="/masters/vehicles">Kho VIN</Link>
            </div>
          </div>

          <main className="wrap">
            {err && <Flash msg={{ ok: false, text: err }} />}
            <Outlet />
          </main>
        </div>
      </div>

      <Toast toast={toast} />

      {consentOpen && (
        <div className="vc-modal-backdrop" role="dialog" aria-modal="true" onClick={() => setConsentOpen(false)}>
          <div className="vc-modal" onClick={e => e.stopPropagation()}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12 }}>
              <h3 style={{ margin: 0, fontSize: 16 }}>Xác nhận Đồng thuận Dữ liệu NĐ 13/2023</h3>
              <button type="button" className="vc-btn" onClick={() => setConsentOpen(false)}>Đóng</button>
            </div>
            <div className="row" style={{ marginBottom: 10 }}>
              <div><label>Họ và tên *</label><input value={cName} onChange={e => setCName(e.target.value)} /></div>
              <div><label>Email *</label><input type="email" value={cEmail} onChange={e => setCEmail(e.target.value)} /></div>
            </div>
            <VinaConsentCheckbox
              consentProfileAndLogin={cTier1}
              consentPreferencesAndAiHistory={cTier2}
              onChangeTier1={setCTier1}
              onChangeTier2={setCTier2}
              showError={!cTier1}
              disabled={cBusy}
            />
            <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, marginTop: 14, flexWrap: 'wrap' }}>
              <a className="vc-btn" href={`/api/v1/consent/export?download=1&email=${encodeURIComponent(cEmail)}`} target="_blank" rel="noreferrer">
                Tải bản sao JSON
              </a>
              <button
                type="button"
                className="vc-btn vc-btn-primary"
                disabled={cBusy || !cTier1}
                onClick={async () => {
                  setCBusy(true)
                  try {
                    await submitVinaConsent('', {
                      email: cEmail,
                      fullName: cName,
                      role: 'TVBH',
                      systemCode: 'MiniShowroom',
                      consentProfileAndLogin: cTier1,
                      consentPreferencesAndAiHistory: cTier2
                    })
                    notify(true, 'Đã ghi nhận đồng thuận NĐ 13/2023.')
                    setConsentOpen(false)
                  } catch (ex) {
                    notify(false, ex.message)
                  } finally {
                    setCBusy(false)
                  }
                }}
              >
                {cBusy ? 'Đang lưu...' : 'Xác nhận lưu đồng thuận'}
              </button>
            </div>
          </div>
        </div>
      )}

      <VinaCopilotDrawer
        botName="ShowroomCopilot"
        roleLabel="Lễ tân · TVBH · QL Showroom"
        suggestedPrompts={[
          'Kiểm tra xe lái thử và tồn showroom Tucson',
          'Đặt lịch lái thử Accent cho anh Hùng 0903123456 ngày mai',
          'Lập báo giá xe Santa Fe cho chị Lan 0912345678',
          'Xem tỷ lệ chuyển đổi showroom'
        ]}
        welcomeMessage="Xin chào! Tôi là ShowroomCopilot của MiniShowroom. Tôi có thể kiểm tra xe lái thử & tồn VIN, đặt lịch lái thử hoặc lập báo giá lăn bánh (xác nhận trước khi ghi DB)."
        onActionConfirmed={(data) => {
          if (data?.entityCode) {
            notify(true, `ShowroomCopilot đã thực thi (${data.entityCode}).`)
            onOrgChanged()
          }
        }}
      />
    </div>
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
      <Route path="/" element={<Layout orgState={orgState} onOrgChanged={onOrgChanged} toast={toast} notify={notify} />}>
        <Route index element={<DashboardPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="leads" element={<LeadsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="leads/:id" element={<LeadDetailPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="test-drives" element={<TestDrivesPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="quotations" element={<QuotationsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="deals" element={<DealsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="payments" element={<PaymentsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="loans" element={<LoansPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="models" element={<ModelsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="calculator" element={<CalculatorPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="handover" element={<HandoverPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="reports" element={<ReportsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="orgs" element={<OrgsPage orgVersion={orgVersion} onOrgChanged={onOrgChanged} notify={notify} />} />

        <Route path="masters/branches" element={<MasterDataPage resource="branches" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/vehicles" element={<MasterDataPage resource="vehicles" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/consultants" element={<MasterDataPage resource="consultants" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/demo-vehicles" element={<MasterDataPage resource="demo-vehicles" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/customers" element={<MasterDataPage resource="customers" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/tax-rules" element={<MasterDataPage resource="tax-rules" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/accessories" element={<MasterDataPage resource="accessories" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/promotions" element={<MasterDataPage resource="promotions" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/banks" element={<MasterDataPage resource="banks" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/reason-codes" element={<MasterDataPage resource="reason-codes" orgVersion={orgVersion} notify={notify} />} />
        <Route path="masters/trade-ins" element={<MasterDataPage resource="trade-ins" orgVersion={orgVersion} notify={notify} />} />

        <Route path="system/integrations" element={<SystemIntegrationsPage orgVersion={orgVersion} notify={notify} />} />
        <Route path="system/audit" element={<AuditLogsPage orgVersion={orgVersion} notify={notify} />} />
      </Route>
    </Routes>
  )
}
