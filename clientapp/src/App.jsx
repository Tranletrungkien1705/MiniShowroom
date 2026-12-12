import React, { useEffect, useMemo, useRef, useState } from 'react'
import { Routes, Route, NavLink, Link, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api, setClientApiKey } from './api'
import { Flash, Modal, Toast } from './components/Common'
import {
  VinaAppSwitcherButton,
  VinaNotifBell,
  VinaRowDetailHost,
  VinaLanguageSwitcher
} from './vinacore-ui/index.js'
import { VinaCopilotDrawer } from './vinacore-ui/components/VinaCopilotDrawer.jsx'
import { VinaConsentCheckbox, submitVinaConsent } from './vinacore-ui/components/VinaConsentCheckbox.jsx'
import { VinaPageExportProvider, useVinaPageExportContext } from './vinacore-ui/components/VinaPageExportContext.jsx'
import DashboardPage from './pages/DashboardPage'
import LeadsPage from './pages/LeadsPage'
import LeadDetailPage from './pages/LeadDetailPage'
import TestDrivesPage from './pages/TestDrivesPage'
import DealsPage from './pages/DealsPage'
import DealDetailPage from './pages/DealDetailPage'
import ModelsPage from './pages/ModelsPage'
import CalculatorPage from './pages/CalculatorPage'
import HandoverPage from './pages/HandoverPage'
import HandoverDetailPage from './pages/HandoverDetailPage'
import ReportsPage from './pages/ReportsPage'
import OrgsPage from './pages/OrgsPage'
import MasterDataPage from './pages/MasterDataPage'
import QuotationsPage from './pages/QuotationsPage'
import QuotationDetailPage from './pages/QuotationDetailPage'
import PaymentsPage from './pages/PaymentsPage'
import LoansPage from './pages/LoansPage'
import SystemIntegrationsPage from './pages/SystemIntegrationsPage'
import AuditLogsPage from './pages/AuditLogsPage'
import VinHoldAndApprovalsPage from './pages/VinHoldAndApprovalsPage'
import PlateRegistrationPage from './pages/PlateRegistrationPage'

const TIER_1 = 'Tiếp khách & Báo giá'
const TIER_2 = 'Giữ xe, Đặt cọc & Giao xe'
const TIER_3 = 'Vay, Biển số & Báo cáo'
const TIER_4 = 'Danh mục & Hệ thống'

const NAV_ITEMS = [
  { path: '/', label: 'Tổng quan bán hàng', group: TIER_1 },
  { path: '/leads', label: 'Khách đến showroom', group: TIER_1 },
  { path: '/test-drives', label: 'Lịch lái thử', group: TIER_1 },
  { path: '/quotations', label: 'Báo giá lăn bánh', group: TIER_1 },
  { path: '/calculator', label: 'So sánh trả góp', group: TIER_1 },

  { path: '/vin-hold-approvals', label: 'Giữ xe 48h & Duyệt giảm giá', group: TIER_2 },
  { path: '/deals', label: 'Đơn hàng & Hợp đồng', group: TIER_2 },
  { path: '/payments', label: 'Thu tiền & Mã QR', group: TIER_2 },
  { path: '/handover', label: 'Đổi xe, Phụ kiện & Kiểm tra giao xe', group: TIER_2 },

  { path: '/loans', label: 'Hồ sơ vay ngân hàng', group: TIER_3 },
  { path: '/plate-registration', label: 'Thanh toán & Đăng ký biển số', group: TIER_3 },
  { path: '/reports', label: 'Báo cáo tồn kho & kinh doanh', group: TIER_3 },

  { path: '/models', label: 'Mẫu xe & Thông số', group: TIER_4 },
  { path: '/masters/vehicles', label: 'Kho xe thực tế', group: TIER_4 },
  { path: '/masters/branches', label: 'Chi nhánh Showroom', group: TIER_4 },
  { path: '/masters/consultants', label: 'Tư vấn Bán hàng', group: TIER_4 },
  { path: '/masters/demo-vehicles', label: 'Đội xe Lái thử (Demo)', group: TIER_4 },
  { path: '/masters/customers', label: 'Danh sách khách hàng', group: TIER_4 },
  { path: '/masters/tax-rules', label: 'Thuế trước bạ & Phí biển số', group: TIER_4 },
  { path: '/masters/accessories', label: 'Gói phụ kiện', group: TIER_4 },
  { path: '/masters/promotions', label: 'Khuyến mãi & Ngân sách', group: TIER_4 },
  { path: '/masters/banks', label: 'Ngân hàng Đối tác', group: TIER_4 },
  { path: '/masters/reason-codes', label: 'Mã Lý do Mất khách/Hủy', group: TIER_4 },
  { path: '/masters/trade-ins', label: 'Thẩm định Xe cũ (Trade-in)', group: TIER_4 },
  { path: '/orgs', label: 'Quản lý showroom', group: TIER_4 },
  { path: '/system/integrations', label: 'Đồng bộ hệ thống ngoài', group: TIER_4 },
  { path: '/system/audit', label: 'Nhật ký Kiểm toán', group: TIER_4 }
]

// Non-tabular screens: never show page-level export buttons, even if a stale exportConfig exists.
const EXPORT_EXCLUDED_PATHS = ['/', '/calculator', '/orgs']

function Layout({ orgState, onOrgChanged, session, onLogout, toast, notify }) {
  const { exportConfig } = useVinaPageExportContext()
  const [exportBusy, setExportBusy] = useState('')
  const [sidebarCollapsed, setSidebarCollapsed] = useState(false)
  const [mobileOpen, setMobileOpen] = useState(false)
  const [navSearch, setNavSearch] = useState('')
  const [err, setErr] = useState('')
  const [accountOpen, setAccountOpen] = useState(false)
  const [consentOpen, setConsentOpen] = useState(false)
  const [cEmail, setCEmail] = useState('tvbh@showroom.vn')
  const [cName, setCName] = useState('Nhân viên Showroom')
  const [cTier1, setCTier1] = useState(false)
  const [cTier2, setCTier2] = useState(true)
  const [cBusy, setCBusy] = useState(false)
  const consentBackdropDown = useRef(false)
  const navigate = useNavigate()
  const location = useLocation()

  useEffect(() => { setMobileOpen(false) }, [location.pathname])
  useEffect(() => {
    const onKey = (e) => {
      if (e.key === 'Escape') {
        setMobileOpen(false)
        setAccountOpen(false)
        setConsentOpen(false)
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [])

  useEffect(() => {
    if (session?.email) setCEmail(session.email)
    if (session?.name) setCName(session.name)
  }, [session?.email, session?.name])

  const currentItem = NAV_ITEMS.find(n =>
    n.path === location.pathname ||
    (n.path !== '/' && location.pathname.startsWith(`${n.path}/`))
  ) || NAV_ITEMS[0]

  const [openGroups, setOpenGroups] = useState({})
  const toggleGroup = (g) => setOpenGroups(prev => ({ ...prev, [g]: !prev[g] }))

  const canExport = !EXPORT_EXCLUDED_PATHS.includes(location.pathname) &&
    Boolean(exportConfig?.onExportExcel || exportConfig?.onExportPdf)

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

  const handleScreenExport = async (kind) => {
    if (exportBusy) return
    const handler = kind === 'xlsx' ? exportConfig?.onExportExcel : exportConfig?.onExportPdf
    if (!handler) {
      notify(false, `Màn hình "${currentItem.label}" đang tải dữ liệu để xuất ${kind.toUpperCase()}.`)
      return
    }
    setExportBusy(kind); setErr('')
    try {
      await handler()
      notify(true, `Đã xuất ${kind === 'xlsx' ? 'Excel (.xlsx)' : 'PDF (.pdf)'}: ${exportConfig?.title || currentItem.label}`)
    } catch (e) {
      setErr(e.message)
      notify(false, e.message)
    } finally {
      setExportBusy('')
    }
  }

  const handleQuickOrgSwitch = async (apiKey) => {
    if (apiKey === '__manage__') { navigate('/orgs'); return }
    try {
      const res = await api.switchOrg(apiKey)
      notify(true, `Đã chuyển Showroom: ${res.data.name}`)
      onOrgChanged()
    } catch (e) { notify(false, e.message) }
  }

  const ssoAuthority = session?.ssoAuthority || ''
  if (typeof window !== 'undefined' && session?.ssoAuthority) {
    const cleanAuth = String(session.ssoAuthority).replace(/\/+$/, '')
    window.__VINA_SSO_AUTHORITY__ = cleanAuth
    window.__VINACORE_CONFIG__ = { ...(window.__VINACORE_CONFIG__ || {}), ssoBaseUrl: cleanAuth }
  }
  const ssoLoginUrl = `${session?.ssoLoginUrl || '/api/auth/sso/login'}?returnTo=${encodeURIComponent(window.location.pathname + window.location.search + window.location.hash)}`

  return (
    <div className="sr-shell">
      <VinaRowDetailHost />
      <header className="nav vc-topbar">
        <div className="nav-left vc-topbar-left">
          <button
            type="button"
            className="nav-mobile-toggle"
            onClick={() => setMobileOpen(v => !v)}
            aria-label="Mở menu"
            aria-expanded={mobileOpen}
          >
            {mobileOpen ? (
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M18 6 6 18" /><path d="m6 6 12 12" /></svg>
            ) : (
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><line x1="4" x2="20" y1="6" y2="6" /><line x1="4" x2="20" y1="12" y2="12" /><line x1="4" x2="20" y1="18" y2="18" /></svg>
            )}
          </button>
          <button
            type="button"
            className="nav-sidebar-toggle"
            onClick={() => setSidebarCollapsed(v => !v)}
            title={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
            aria-label={sidebarCollapsed ? 'Mở rộng menu trái' : 'Thu gọn menu trái'}
          >
            {sidebarCollapsed ? (
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect width="18" height="18" x="3" y="3" rx="2" /><path d="M9 3v18" /><path d="m14 9 3 3-3 3" /></svg>
            ) : (
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.9" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><rect width="18" height="18" x="3" y="3" rx="2" /><path d="M9 3v18" /><path d="m16 15-3-3 3-3" /></svg>
            )}
          </button>
          <VinaAppSwitcherButton />
          <Link to="/" className="brand" style={{ textDecoration: 'none' }}>
            <span className="brand-badge">SR</span>
            <span>MiniShowroom</span>
          </Link>
        </div>

        <div className="sr-top-context">
          <span className="sr-top-crumb-group">{currentItem.group}</span>
          <span className="sr-top-crumb-sep">/</span>
          <span className="sr-top-crumb-title">{currentItem.label}</span>
        </div>

        <div className="nav-right">
          <VinaNotifBell />
          <VinaLanguageSwitcher />
          <div className="nav-org">
            <select aria-label="Chuyển Showroom" value={orgState?.currentApiKey || ''} onChange={e => handleQuickOrgSwitch(e.target.value)}>
              {(orgState?.items || []).map(o => <option key={o.id} value={o.apiKey}>{o.name}</option>)}
              <option value="__manage__">+ Quản lý Showroom…</option>
            </select>
          </div>
          <div className="nav-exports">
            <button type="button" className="btn sm nav-sso" onClick={() => setAccountOpen(true)}>
              {`${session?.name || session?.email || 'Tài khoản'}`}
            </button>
            <button type="button" className="btn sm gray" onClick={onLogout}>Đăng xuất</button>
          </div>
        </div>
      </header>

      <div className="sr-body">
        {mobileOpen && <div className="sr-backdrop" onClick={() => setMobileOpen(false)} />}
        <aside className={`sr-sidebar ${sidebarCollapsed ? 'collapsed' : ''} ${mobileOpen ? 'mobile-open' : ''}`} aria-label="Điều hướng MiniShowroom">
          <div className="sr-sidebar-head">
            <span className="sr-sidebar-title">Menu chức năng</span>
            <button type="button" className="btn xs gray sr-mobile-only" onClick={() => setMobileOpen(false)}>Đóng</button>
          </div>

          <div className="sr-sidebar-search">
            <input placeholder="Lọc nhanh menu…" value={navSearch} onChange={e => setNavSearch(e.target.value)} aria-label="Lọc nhanh menu" />
          </div>

          <nav className="sr-subnav">
            {groupedNav.map(grp => {
              const isOpen = Boolean(navSearch.trim()) || Boolean(openGroups[grp.group])
              return (
                <div key={grp.group} className="sr-nav-group-wrap">
                  <button
                    type="button"
                    className={`sr-nav-group sr-nav-group-btn${isOpen ? ' is-open' : ''}`}
                    aria-expanded={isOpen}
                    onClick={() => toggleGroup(grp.group)}
                  >
                    <span className="sr-nav-group-label">{grp.group}</span>
                    <span className="sr-nav-group-chev" aria-hidden="true">
                      {isOpen ? (
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="m6 9 6 6 6-6" /></svg>
                      ) : (
                        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round"><path d="m9 18 6-6-6-6" /></svg>
                      )}
                    </span>
                  </button>
                  {isOpen && grp.items.map(item => (
                    <NavLink
                      key={item.path}
                      to={item.path}
                      end={item.path === '/'}
                      onClick={() => setMobileOpen(false)}
                      className={({ isActive }) => `sr-sublink ${isActive ? 'active' : ''}`}
                      title={item.label}
                    >
                      <span className="sr-sublink-dot" />
                      <span>{item.label}</span>
                    </NavLink>
                  ))}
                </div>
              )
            })}
          </nav>

          <div className="sr-sidebar-foot">
            <button
              type="button"
              className="btn xs ghost"
              onClick={() => { setMobileOpen(false); setConsentOpen(true) }}
            >
              Riêng tư NĐ 13/2023
            </button>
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
              {canExport && exportConfig?.onExportExcel && (
                <button
                  type="button"
                  className="btn xs nav-export"
                  disabled={!!exportBusy}
                  onClick={() => handleScreenExport('xlsx')}
                  title={`Xuất Excel (.xlsx) · ${exportConfig?.title || currentItem.label}`}
                >
                  {exportBusy === 'xlsx' ? 'Đang xuất…' : 'Xuất Excel (.xlsx)'}
                </button>
              )}
              {canExport && exportConfig?.onExportPdf && (
                <button
                  type="button"
                  className="btn xs nav-export-pdf"
                  disabled={!!exportBusy}
                  onClick={() => handleScreenExport('pdf')}
                  title={`In / Tải PDF · ${exportConfig?.title || currentItem.label}`}
                >
                  {exportBusy === 'pdf' ? 'Đang tạo PDF…' : 'In / Tải PDF'}
                </button>
              )}
              <Link className="btn xs ghost" to="/reports">Báo cáo</Link>
              <Link className="btn xs ghost" to="/handover">Hóa đơn & Kiểm tra giao xe</Link>
              <Link className="btn xs ghost" to="/masters/vehicles">Kho xe</Link>
            </div>
          </div>

          <main className="wrap">
            {err && <Flash msg={{ ok: false, text: err }} />}
            <Outlet />
          </main>
        </div>
      </div>

      <Toast toast={toast} />

      {accountOpen && session?.authenticated && (
        <Modal title="Tài khoản & Tổ chức (MiniSSO Tập trung)" onClose={() => setAccountOpen(false)}>
          <dl className="dl" style={{ marginBottom: 14 }}>
            <dt>Tổ chức</dt><dd><strong>{session.tenant || '—'}</strong></dd>
            <dt>Người dùng</dt><dd>{session.name || '—'}</dd>
            <dt>Email</dt><dd>{session.email || '—'}</dd>
            <dt>Vai trò</dt><dd>{(session.roles || []).join(', ') || 'TVBH'}</dd>
          </dl>
          <div className="actions" style={{ justifyContent: 'space-between' }}>
            <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
              <a
                href={`${ssoAuthority}/privacy-consent`}
                target="_blank"
                rel="noreferrer"
                className="btn ghost sm"
              >
                Quản trị tài khoản &amp; NĐ 13
              </a>
              <button type="button" className="btn gray sm" onClick={() => { setAccountOpen(false); setConsentOpen(true) }}>
                Cài đặt NĐ 13 tại chỗ
              </button>
            </div>
            <button type="button" className="btn danger sm" onClick={() => { setAccountOpen(false); onLogout() }}>
              Đăng xuất SSO
            </button>
          </div>
        </Modal>
      )}

      {consentOpen && (
        <div
          className="vc-modal-backdrop"
          role="dialog"
          aria-modal="true"
          onMouseDown={e => { consentBackdropDown.current = e.target === e.currentTarget }}
          onClick={e => {
            if (consentBackdropDown.current && e.target === e.currentTarget) setConsentOpen(false)
            consentBackdropDown.current = false
          }}
        >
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
        providerLabel="Gemini 3.5 Flash"
        roleLabel="Lễ tân · TVBH · QL Showroom"
        ssoLoginUrl={ssoLoginUrl}
        suggestedPrompts={[
          'Kiểm tra xe lái thử và tồn showroom Tucson',
          'Đặt lịch lái thử Accent cho khách hàng vào ngày mai',
          'Lập báo giá xe Santa Fe cho khách hàng',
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
  const [session, setSession] = useState({ checked: false, authenticated: false })
  const [ssoError, setSsoError] = useState(() => new URLSearchParams(window.location.search).get('sso_error') || '')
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

  const refreshSession = () => {
    api.authSession()
      .then(r => setSession({ ...(r.data || {}), checked: true }))
      .catch(() => setSession(prev => ({ ...prev, authenticated: false, checked: true })))
  }

  useEffect(() => {
    const sp = new URLSearchParams(window.location.search)
    const ssoErr = sp.get('sso_error')
    if (ssoErr) {
      setSsoError(ssoErr)
      sp.delete('sso_error')
      const qs = sp.toString()
      window.history.replaceState({}, '', `${window.location.pathname}${qs ? `?${qs}` : ''}${window.location.hash}`)
    }
    refreshSession()
  }, [])

  useEffect(() => { refreshOrgs() }, [orgVersion])
  const onOrgChanged = () => setOrgVersion(v => v + 1)

  const handleStartSsoLogin = (url) => {
    window.location.assign(url || `${session?.ssoLoginUrl || '/api/auth/sso/login'}?returnTo=${encodeURIComponent(window.location.pathname + window.location.search + window.location.hash)}`)
  }

  const ssoRetrying = Boolean(
    ssoError &&
      (() => {
        try {
          return sessionStorage.getItem('vc_sso_retried') !== '1'
        } catch {
          return false
        }
      })()
  )

  useEffect(() => {
    if (session.authenticated) {
      try { sessionStorage.removeItem('vc_sso_retried') } catch {}
      return
    }
    if (!session.checked) return
    if (!ssoError) {
      handleStartSsoLogin()
      return
    }
    try {
      if (sessionStorage.getItem('vc_sso_retried') !== '1') {
        const t = setTimeout(() => {
          try { sessionStorage.setItem('vc_sso_retried', '1') } catch {}
          handleStartSsoLogin()
        }, 1200)
        return () => clearTimeout(t)
      }
    } catch {}
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [session.checked, session.authenticated, ssoError])

  const handleLogout = async () => {
    try {
      const res = await api.authLogout()
      setSession(prev => prev ? { ...prev, authenticated: false, name: null, email: null, roles: [] } : null)
      if (res.data?.ssoLogoutUrl) {
        window.location.assign(res.data.ssoLogoutUrl)
        return
      }
      refreshSession()
      notify(true, 'Đã đăng xuất khỏi MiniShowroom.')
    } catch (e) {
      notify(false, e.message)
    }
  }

  const fullPage = { minHeight: '100dvh', display: 'grid', placeItems: 'center', background: '#0f172a', color: '#e2e8f0', padding: 16 }

  if (!session.checked || (!session.authenticated && (!ssoError || ssoRetrying))) {
    return (
      <div style={fullPage}>
        <div style={{ textAlign: 'center', fontSize: 15, fontWeight: 600 }}>Đang đồng bộ phiên đăng nhập tập trung MiniSSO...</div>
      </div>
    )
  }

  if (!session.authenticated) {
    return (
      <div style={fullPage}>
        <div style={{ background: '#fff', color: '#0f172a', borderRadius: 14, padding: '28px 26px', maxWidth: 380, width: '100%', textAlign: 'center', boxShadow: '0 20px 50px rgba(0,0,0,.35)' }}>
          <h2 style={{ marginBottom: 6 }}>MiniShowroom</h2>
          <p className="muted" style={{ margin: '0 0 16px' }}>Đăng nhập MiniSSO chưa hoàn tất ({ssoError}). Vui lòng thử lại.</p>
          <button type="button" className="btn" style={{ width: '100%' }} onClick={() => handleStartSsoLogin()}>
            Đăng nhập qua MiniSSO
          </button>
        </div>
      </div>
    )
  }

  return (
    <VinaPageExportProvider>
      <Routes>
        <Route
          path="/"
          element={
            <Layout
              orgState={orgState}
              onOrgChanged={onOrgChanged}
              session={session}
              onLogout={handleLogout}
              toast={toast}
              notify={notify}
            />
          }
        >
          <Route index element={<DashboardPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="leads" element={<LeadsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="leads/:id" element={<LeadDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="test-drives" element={<TestDrivesPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="quotations" element={<QuotationsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="quotations/new" element={<QuotationDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="quotations/:id" element={<QuotationDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="vin-hold-approvals" element={<VinHoldAndApprovalsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="deals" element={<DealsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="deals/new" element={<DealDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="deals/:id" element={<DealDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="payments" element={<PaymentsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="loans" element={<LoansPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="plate-registration" element={<PlateRegistrationPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="models" element={<ModelsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="calculator" element={<CalculatorPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="handover" element={<HandoverPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="handover/:dealId" element={<HandoverDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="reports" element={<ReportsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="orgs" element={<OrgsPage orgVersion={orgVersion} onOrgChanged={onOrgChanged} notify={notify} session={session} />} />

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
    </VinaPageExportProvider>
  )
}
