import { ShowroomPending } from './components/showroomMotion.jsx'
import { useSuiteChrome } from './components/suiteMotion.jsx'
import React, { useEffect, useMemo, useRef, useState } from 'react'
import { Routes, Route, Link, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api } from './api'
import { Flash, Modal, Toast, hydrateShowroomMedia } from './components/Common'
import {
  VinaNotifBell,
  VinaRowDetailHost,
  VinaLanguageSwitcher
} from './vinacore-ui/index.js'
import { VinaSkyTopbar } from './vinacore-ui/components/VinaSkyTopbar.jsx'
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
import ShowroomPaymentDetailPage from './pages/ShowroomPaymentDetailPage'
import LoansPage from './pages/LoansPage'
import LoanDetailPage from './pages/LoanDetailPage'
import SystemIntegrationsPage from './pages/SystemIntegrationsPage'
import AuditLogsPage from './pages/AuditLogsPage'
import VinHoldAndApprovalsPage from './pages/VinHoldAndApprovalsPage'
import VinHoldDetailPage from './pages/VinHoldDetailPage'
import PlateRegistrationPage from './pages/PlateRegistrationPage'
import PlateRegistrationDetailPage from './pages/PlateRegistrationDetailPage'
import VinPnlEscrowPage from './pages/VinPnlEscrowPage'
import TradeInAppraisalPage from './pages/TradeInAppraisalPage'

const TIER_1 = 'Tiếp khách & Báo giá'
const TIER_2 = 'Giữ xe & Giao xe'
const TIER_3 = 'Vay, Biển số & Báo cáo'
const TIER_4 = 'Danh mục & Hệ thống'

const NAV_ITEMS = [
  { path: '/', label: 'Tổng quan bán hàng', group: TIER_1, groupId: 'leads' },
  { path: '/leads', label: 'Khách đến showroom', group: TIER_1, groupId: 'leads' },
  { path: '/test-drives', label: 'Lịch lái thử', group: TIER_1, groupId: 'leads' },
  { path: '/quotations', label: 'Báo giá lăn bánh', group: TIER_1, groupId: 'leads' },
  { path: '/calculator', label: 'So sánh trả góp', group: TIER_1, groupId: 'leads' },

  { path: '/vin-hold-approvals', label: 'Giữ xe 48h & Duyệt giảm giá', group: TIER_2, groupId: 'deals' },
  { path: '/deals', label: 'Đơn hàng & Hợp đồng', group: TIER_2, groupId: 'deals' },
  { path: '/trade-in-160', label: 'Thu cũ đổi mới (160 điểm)', group: TIER_2, groupId: 'deals' },
  { path: '/payments', label: 'Thu tiền & Mã QR', group: TIER_2, groupId: 'deals' },
  { path: '/handover', label: 'Đổi xe, Phụ kiện & Kiểm tra giao xe', group: TIER_2, groupId: 'deals' },

  { path: '/loans', label: 'Hồ sơ vay ngân hàng', group: TIER_3, groupId: 'finance' },
  { path: '/vin-pnl', label: 'Lãi lỗ VIN & Vay 3 bên', group: TIER_3, groupId: 'finance' },
  { path: '/plate-registration', label: 'Thanh toán & Đăng ký biển số', group: TIER_3, groupId: 'finance' },
  { path: '/reports', label: 'Báo cáo tồn kho & kinh doanh', group: TIER_3, groupId: 'finance' },

  { path: '/models', label: 'Mẫu xe & Thông số', group: TIER_4, groupId: 'masters' },
  { path: '/masters/vehicles', label: 'Kho xe thực tế', group: TIER_4, groupId: 'masters' },
  { path: '/masters/branches', label: 'Chi nhánh Showroom', group: TIER_4, groupId: 'masters' },
  { path: '/masters/consultants', label: 'Tư vấn Bán hàng', group: TIER_4, groupId: 'masters' },
  { path: '/masters/demo-vehicles', label: 'Đội xe Lái thử (Demo)', group: TIER_4, groupId: 'masters' },
  { path: '/masters/customers', label: 'Danh sách khách hàng', group: TIER_4, groupId: 'masters' },
  { path: '/masters/tax-rules', label: 'Thuế trước bạ & Phí biển số', group: TIER_4, groupId: 'masters' },
  { path: '/masters/accessories', label: 'Gói phụ kiện', group: TIER_4, groupId: 'masters' },
  { path: '/masters/promotions', label: 'Khuyến mãi & Ngân sách', group: TIER_4, groupId: 'masters' },
  { path: '/masters/banks', label: 'Ngân hàng Đối tác', group: TIER_4, groupId: 'masters' },
  { path: '/masters/reason-codes', label: 'Mã Lý do Mất khách/Hủy', group: TIER_4, groupId: 'masters' },
  { path: '/masters/trade-ins', label: 'Thẩm định Xe cũ (Trade-in)', group: TIER_4, groupId: 'masters' },
  { path: '/orgs', label: 'Quản lý showroom', group: TIER_4, groupId: 'masters' },
  { path: '/system/integrations', label: 'Đồng bộ hệ thống ngoài', group: TIER_4, groupId: 'masters' },
  { path: '/system/audit', label: 'Nhật ký Kiểm toán', group: TIER_4, groupId: 'masters' }
]

// Non-tabular screens: never show page-level export buttons, even if a stale exportConfig exists.
const EXPORT_EXCLUDED_PATHS = ['/', '/calculator', '/orgs']

function Layout({ orgState, onOrgChanged, session, onLogout, toast, notify }) {
  const motionRoot = useSuiteChrome()
  const { exportConfig } = useVinaPageExportContext()
  const [exportBusy, setExportBusy] = useState('')
  const [err, setErr] = useState('')
  const [accountOpen, setAccountOpen] = useState(false)
  const [assistantRequest, setAssistantRequest] = useState(0)
  const [assistantOpen, setAssistantOpen] = useState(false)
  const assistantLauncherRef = useRef(null)
  const [consentOpen, setConsentOpen] = useState(false)
  const [cEmail, setCEmail] = useState('tvbh@showroom.vn')
  const [cName, setCName] = useState('Nhân viên Showroom')
  const [cTier1, setCTier1] = useState(false)
  const [cTier2, setCTier2] = useState(true)
  const [cBusy, setCBusy] = useState(false)
  const consentBackdropDown = useRef(false)
  const navigate = useNavigate()
  const location = useLocation()

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === 'Escape') {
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

  const normalizedPath = location.pathname.startsWith('/vin-hold/')
    ? `/vin-hold-approvals${location.pathname.slice('/vin-hold'.length)}`
    : location.pathname

  const currentItem = NAV_ITEMS.find(n =>
    n.path === normalizedPath ||
    (n.path !== '/' && normalizedPath.startsWith(`${n.path}/`))
  ) || NAV_ITEMS[0]

  const canExport = !EXPORT_EXCLUDED_PATHS.includes(location.pathname) &&
    Boolean(exportConfig?.onExportExcel || exportConfig?.onExportPdf)

  const topbarGroups = useMemo(() => {
    const groups = []
    for (const item of NAV_ITEMS) {
      let g = groups.find(x => x.id === item.groupId)
      if (!g) {
        g = { id: item.groupId, label: item.group, items: [] }
        groups.push(g)
      }
      g.items.push({
        id: item.path,
        label: item.label,
        to: item.path,
        end: item.path === '/'
      })
    }
    return groups
  }, [])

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

  const handleQuickOrgSwitch = async (orgId) => {
    if (orgId === '__manage__') { navigate('/orgs'); return }
    try {
      const res = await api.switchOrg({ orgId })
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
    <div className="vsky-shell sr-shell" data-suite-motion-root="" ref={motionRoot}>
      <VinaRowDetailHost />
      <VinaSkyTopbar
        brandName="MiniShowroom"
        brandSub=""
        brandMark="SR"
        onBrandClick={() => navigate('/')}
        groups={topbarGroups}
        activePath={normalizedPath}
        onNavigate={(item) => { if (item?.to) navigate(item.to) }}
        showAppSwitcher={true}
        rightSlot={
          <>
            <button
              type="button"
              className="btn sm ghost sr-copilot-launcher"
              ref={assistantLauncherRef}
              aria-label="Mở ShowroomCopilot (Alt+C)"
              aria-haspopup="dialog"
              aria-expanded={assistantOpen}
              onClick={() => setAssistantRequest(key => key + 1)}
            >
              <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9L12 3zM19 16l.8 2.2L22 19l-2.2.8L19 22l-.8-2.2L16 19l2.2-.8L19 16z" /></svg>
            </button>
            <VinaNotifBell />
            <VinaLanguageSwitcher />
            <div className="nav-org">
              <select aria-label="Chuyển Showroom" value={orgState?.currentOrgId || ''} onChange={e => handleQuickOrgSwitch(e.target.value)}>
                {(orgState?.items || []).map(o => <option key={o.id} value={o.id}>{o.name}</option>)}
                <option value="__manage__">+ Quản lý Showroom…</option>
              </select>
            </div>
            <button type="button" className="btn sm nav-sso" onClick={() => setAccountOpen(true)}>
              {`${session?.name || session?.email || 'Tài khoản'}`}
            </button>
            <button type="button" className="btn sm gray sr-logout-btn" onClick={onLogout}>Đăng xuất</button>
          </>
        }
      />

      <main className="vsky-main">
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
            <button type="button" className="btn xs ghost" onClick={() => setConsentOpen(true)}>
              Riêng tư NĐ 13/2023
            </button>
          </div>
        </div>

        <div className="wrap">
          {err && <Flash msg={{ ok: false, text: err }} />}
          <Outlet />
        </div>
      </main>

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
              <a className="vc-btn" href="/api/v1/consent/export?download=1" target="_blank" rel="noreferrer">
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
        inlinePhoneLauncher={{ requestId: assistantRequest, focusRef: assistantLauncherRef, onOpenChange: setAssistantOpen }}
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

  useEffect(() => { if (session.authenticated) refreshOrgs() }, [session.authenticated, orgVersion])
  const [mediaReady, setMediaReady] = useState(false)
  useEffect(() => {
    if (session.authenticated) hydrateShowroomMedia().catch(e => console.warn(e.message)).finally(() => setMediaReady(true))
  }, [session.authenticated, orgVersion])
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
      try { sessionStorage.removeItem('vc_sso_retried') } catch (err) { console.warn('Không xóa được trạng thái SSO retry:', err) }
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
          try { sessionStorage.setItem('vc_sso_retried', '1') } catch (err) { console.warn('Không lưu được trạng thái SSO retry:', err) }
          handleStartSsoLogin()
        }, 1200)
        return () => clearTimeout(t)
      }
    } catch (err) { console.warn('sessionStorage không khả dụng khi kiểm tra SSO retry:', err) }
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
    return <ShowroomPending full scene="session" label="Đang đồng bộ phiên đăng nhập tập trung MiniSSO..." />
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

  if (!mediaReady) return <ShowroomPending full scene="data" label="Đang mở showroom..." />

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
          <Route path="vin-hold-approvals/:id" element={<VinHoldDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="vin-hold/:id" element={<VinHoldDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="deals" element={<DealsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="deals/new" element={<DealDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="deals/:id" element={<DealDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="payments" element={<PaymentsPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="payments/:id" element={<ShowroomPaymentDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="loans" element={<LoansPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="loans/:id" element={<LoanDetailPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="vin-pnl" element={<VinPnlEscrowPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="trade-in-160" element={<TradeInAppraisalPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="plate-registration" element={<PlateRegistrationPage orgVersion={orgVersion} notify={notify} />} />
          <Route path="plate-registration/:id" element={<PlateRegistrationDetailPage orgVersion={orgVersion} notify={notify} />} />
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
