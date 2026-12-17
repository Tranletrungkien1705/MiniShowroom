import React, { useCallback, useEffect, useMemo, useState } from 'react'
import { api, fmtDateTime, fmtMoney } from '../api'
import { Badge, Flash, Modal } from '../components/Common'
import {
  VinaAuditDiffDrawer,
  VinaEmptyState,
  VinaFloatingBulkBar,
  VinaKpiStrip,
  VinaListToolbar,
  VinaSavedViewsBar,
  VinaSkeletonTable,
  useVinaPageExport
} from '../vinacore-ui/index.js'

const STANDARD_CATEGORIES = [
  { code: 'ENGINE_TRANSMISSION', name: 'Động cơ & Hộp số', maxPoints: 35 },
  { code: 'CHASSIS_SAFETY', name: 'Khung gầm & An toàn (không đâm đụng/ngập nước)', maxPoints: 35 },
  { code: 'EXTERIOR_PAINT', name: 'Ngoại thất & Sơn zin', maxPoints: 25 },
  { code: 'INTERIOR_ELECTRICAL', name: 'Nội thất & Điện', maxPoints: 25 },
  { code: 'TIRES_BRAKES_SUSPENSION', name: 'Lốp, Phanh & Hệ thống treo', maxPoints: 20 },
  { code: 'LEGAL_HISTORY', name: 'Hồ sơ pháp lý & Lịch sử bảo dưỡng', maxPoints: 20 }
]

const STATUS_META = {
  PendingApproval: { text: 'Chờ duyệt giá thu mua', css: 'warning' },
  Approved: { text: 'Đã duyệt giá thu mua', css: 'info' },
  OffsetApplied: { text: 'Đã cấn trừ HĐ xe mới', css: 'success' },
  Rejected: { text: 'Từ chối / Cảnh báo đỏ', css: 'danger' }
}

const GRADE_META = {
  A: { text: 'Hạng A (Xuất sắc)', css: 'success' },
  B: { text: 'Hạng B (Đạt chuẩn)', css: 'info' },
  C: { text: 'Hạng C (Trung bình)', css: 'warning' },
  Reject: { text: 'Reject (Không đạt)', css: 'danger' }
}

const NEW_CAR_PRESETS = [
  { name: 'Hyundai Santa Fe Prestige 2026', price: 1_265_000_000 },
  { name: 'Honda CR-V L AWD 2026', price: 1_250_000_000 },
  { name: 'Toyota Innova Cross HEV 2026', price: 990_000_000 },
  { name: 'Hyundai Tucson 2.0 Đặc biệt 2026', price: 919_000_000 },
  { name: 'Toyota Corolla Cross 1.8HEV 2026', price: 905_000_000 }
]

const TRADEIN_AUDIT_LABELS = {
  status: 'Mã trạng thái',
  statusLabel: 'Trạng thái hồ sơ',
  totalScore: 'Tổng điểm giám định (/160)',
  grade: 'Phân hạng chất lượng',
  floodDamage: 'Cờ đỏ ngập nước / thủy kích',
  structuralFrameDamage: 'Cờ đỏ đâm đụng khung gầm',
  marketPriceVnd: 'Giá thị trường tham chiếu (VNĐ)',
  refurbCostVnd: 'Chi phí dọn xe dự kiến (VNĐ)',
  targetMarginVnd: 'Biên lợi nhuận mục tiêu (VNĐ)',
  recommendedOfferVnd: 'Giá đề xuất thu mua (VNĐ)',
  approvedOfferVnd: 'Giá thu mua đã duyệt (VNĐ)',
  executiveOverride: 'Duyệt ngoại lệ Giám đốc',
  linkedContractCode: 'Mã HĐ xe mới liên kết',
  newCarModelName: 'Mẫu xe mới khách mua',
  newCarPriceVnd: 'Giá trị HĐ xe mới (VNĐ)',
  contractOffsetVnd: 'Giá trị cấn trừ HĐ (VNĐ)',
  remainingCashDueVnd: 'Số tiền còn phải thanh toán (VNĐ)',
  updatedBy: 'Người thực hiện',
  note: 'Ghi chú thẩm định'
}

function fmtCompactVnd(val) {
  const n = Number(val || 0)
  const abs = Math.abs(n)
  const sign = n < 0 ? '-' : ''
  if (abs >= 1_000_000_000) return `${sign}${(abs / 1_000_000_000).toFixed(2)} tỷ`
  if (abs >= 1_000_000) return `${sign}${(abs / 1_000_000).toFixed(1)} tr`
  return fmtMoney(n)
}

function fmtKm(n) {
  return `${Number(n || 0).toLocaleString('vi-VN')} km`
}

function computeClientGrade(totalScore, floodDamage, structuralFrameDamage) {
  if (floodDamage || structuralFrameDamage) return 'Reject'
  if (totalScore >= 145) return 'A'
  if (totalScore >= 135) return 'B'
  if (totalScore >= 110) return 'C'
  return 'Reject'
}

function makeDefaultCreateForm() {
  return {
    plateNumber: '',
    modelName: '',
    brand: '',
    modelYear: 2022,
    mileageKm: 32000,
    exteriorColor: 'Trắng Ngọc Trai',
    vin: '',
    customerName: '',
    customerPhone: '',
    branchName: 'SR Cầu Giấy',
    appraiserName: 'KTV Trần Quốc Việt',
    floodDamage: false,
    structuralFrameDamage: false,
    marketPriceVnd: 750_000_000,
    refurbCostVnd: 12_000_000,
    targetMarginVnd: 45_000_000,
    note: '',
    categories: STANDARD_CATEGORIES.map(c => ({
      categoryCode: c.code,
      name: c.name,
      maxPoints: c.maxPoints,
      score: Math.round(c.maxPoints * 0.9),
      findings: 'Kiểm tra đạt tiêu chuẩn kỹ thuật đại lý.',
      estimatedRepairVnd: 0
    }))
  }
}

export default function TradeInAppraisalPage({ orgVersion, notify }) {
  const [summary, setSummary] = useState(null)
  const [loadingSummary, setLoadingSummary] = useState(true)
  const [items, setItems] = useState([])
  const [statusCounts, setStatusCounts] = useState({})
  const [gradeCounts, setGradeCounts] = useState({})
  const [loadingList, setLoadingList] = useState(true)
  const [err, setErr] = useState('')

  // Filters & bulk selection
  const [q, setQ] = useState('')
  const [statusFilter, setStatusFilter] = useState('')
  const [gradeFilter, setGradeFilter] = useState('')
  const [selectedIds, setSelectedIds] = useState([])
  const [batchBusy, setBatchBusy] = useState(false)

  // Create 160-point appraisal modal
  const [createOpen, setCreateOpen] = useState(false)
  const [form, setForm] = useState(() => makeDefaultCreateForm())
  const [createBusy, setCreateBusy] = useState(false)
  const [createErr, setCreateErr] = useState('')

  // Detail & Approve modal
  const [detailItem, setDetailItem] = useState(null)
  const [detailLoading, setDetailLoading] = useState(false)
  const [approveOfferVnd, setApproveOfferVnd] = useState(0)
  const [approveOverride, setApproveOverride] = useState(false)
  const [approveOverrideReason, setApproveOverrideReason] = useState('')
  const [approveNote, setApproveNote] = useState('')
  const [approveBusy, setApproveBusy] = useState(false)
  const [approveErr, setApproveErr] = useState('')

  // 1-Click Contract Offset modal
  const [offsetTarget, setOffsetTarget] = useState(null)
  const [offsetContractCode, setOffsetContractCode] = useState('')
  const [offsetNewCarModel, setOffsetNewCarModel] = useState(NEW_CAR_PRESETS[0].name)
  const [offsetNewCarPrice, setOffsetNewCarPrice] = useState(NEW_CAR_PRESETS[0].price)
  const [offsetAmountVnd, setOffsetAmountVnd] = useState(0)
  const [offsetNote, setOffsetNote] = useState('')
  const [offsetBusy, setOffsetBusy] = useState(false)
  const [offsetErr, setOffsetErr] = useState('')

  // Audit Diff Drawer
  const [auditDrawer, setAuditDrawer] = useState({
    open: false,
    title: '',
    subtitle: '',
    entries: []
  })

  const loadSummary = useCallback(async () => {
    setLoadingSummary(true)
    try {
      const r = await api.tradeInSummary()
      setSummary(r.data)
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoadingSummary(false)
    }
  }, [])

  const loadAppraisals = useCallback(async () => {
    setLoadingList(true)
    setErr('')
    try {
      const r = await api.tradeInAppraisals({
        q,
        status: statusFilter,
        grade: gradeFilter
      })
      setItems(r.data?.items || [])
      setStatusCounts(r.data?.statusCounts || {})
      setGradeCounts(r.data?.gradeCounts || {})
    } catch (e) {
      setErr(e.message)
    } finally {
      setLoadingList(false)
    }
  }, [q, statusFilter, gradeFilter])

  useEffect(() => { loadSummary() }, [loadSummary, orgVersion])
  useEffect(() => { loadAppraisals() }, [loadAppraisals, orgVersion])

  // Export integration
  useVinaPageExport(() => {
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '')
    const payload = {
      title: 'Bảng Thẩm định Thu cũ Đổi mới 160 Điểm & Cấn trừ Hợp đồng Xe mới',
      subtitle: `${items.length} hồ sơ · Đạt chuẩn ≥135/160: ${summary?.qualifiedRatePct ?? 0}% · Tổng thu mua ${fmtMoney(summary?.totalAcquisitionValueVnd)}`,
      columns: ['Mã hồ sơ', 'Biển số', 'Xe cũ', 'Khách hàng', 'Điểm /160', 'Hạng', 'Cờ đỏ', 'Giá thị trường', 'Chi phí dọn', 'Giá đề xuất', 'Giá duyệt', 'Trạng thái', 'HĐ xe mới', 'Còn thanh toán'],
      rows: items.map(a => [
        a.appraisalCode, a.plateNumber, `${a.modelName} (${a.modelYear})`, a.customerName,
        `${a.totalScore}/160`, a.grade,
        a.hasRedFlag ? (a.floodDamage && a.structuralFrameDamage ? 'Ngập nước + Khung gầm' : a.floodDamage ? 'Ngập nước' : 'Đâm đụng khung gầm') : 'Sạch',
        a.marketPriceVnd, a.refurbCostVnd, a.recommendedOfferVnd, a.approvedOfferVnd,
        a.statusLabel, a.linkedContractCode || '—', a.remainingCashDueVnd
      ])
    }
    return {
      title: payload.title,
      onExportExcel: () => api.exportTableExcel({ ...payload, fileName: `MiniShowroom-ThuCu160Diem-${today}.xlsx` }),
      onExportPdf: () => api.exportTablePdf({ ...payload, fileName: `MiniShowroom-ThuCu160Diem-${today}.pdf` })
    }
  }, [items, summary])

  // Eligible rows for bulk approve
  const approvableItems = useMemo(
    () => items.filter(a => a.canApprove),
    [items]
  )

  const toggleSelectRow = (id) => {
    setSelectedIds(prev => prev.includes(id) ? prev.filter(x => x !== id) : [...prev, id])
  }

  const toggleSelectAllApprovable = () => {
    if (selectedIds.length === approvableItems.length && approvableItems.length > 0) {
      setSelectedIds([])
    } else {
      setSelectedIds(approvableItems.map(a => a.id))
    }
  }

  // Open detail & approve modal
  const openDetail = async (item) => {
    setDetailItem(item)
    setApproveOfferVnd(item.approvedOfferVnd > 0 ? item.approvedOfferVnd : item.recommendedOfferVnd)
    setApproveOverride(false)
    setApproveOverrideReason('')
    setApproveNote('')
    setApproveErr('')
    setDetailLoading(true)
    try {
      const r = await api.tradeInAppraisal(item.id)
      const fresh = r.data
      setDetailItem(fresh)
      setApproveOfferVnd(fresh.approvedOfferVnd > 0 ? fresh.approvedOfferVnd : fresh.recommendedOfferVnd)
    } catch (e) {
      setApproveErr(e.message)
    } finally {
      setDetailLoading(false)
    }
  }

  // Open 1-click contract offset modal
  const openOffsetModal = (item) => {
    const seq = String(140 + Number(item.id || 1)).padStart(4, '0')
    setOffsetTarget(item)
    setOffsetContractCode(`HDX-2026-${seq}`)
    setOffsetNewCarModel(NEW_CAR_PRESETS[0].name)
    setOffsetNewCarPrice(NEW_CAR_PRESETS[0].price)
    setOffsetAmountVnd(item.approvedOfferVnd || item.recommendedOfferVnd)
    setOffsetNote('')
    setOffsetErr('')
  }

  // Open audit drawer
  const openAuditDrawer = async (item) => {
    try {
      const r = await api.tradeInAudit(item.id)
      setAuditDrawer({
        open: true,
        title: `Lịch sử kiểm toán · ${item.appraisalCode}`,
        subtitle: `${item.plateNumber} · ${item.modelName} (${item.modelYear}) · KH ${item.customerName}`,
        entries: r.data?.entries || []
      })
    } catch (e) {
      notify(false, e.message)
    }
  }

  // Create form derived calculations
  const createTotalScore = useMemo(
    () => form.categories.reduce((sum, c) => sum + (Number(c.score) || 0), 0),
    [form.categories]
  )
  const createGrade = useMemo(
    () => computeClientGrade(createTotalScore, form.floodDamage, form.structuralFrameDamage),
    [createTotalScore, form.floodDamage, form.structuralFrameDamage]
  )
  const createRecommendedOffer = useMemo(
    () => Math.max(0, (Number(form.marketPriceVnd) || 0) - (Number(form.refurbCostVnd) || 0) - (Number(form.targetMarginVnd) || 0)),
    [form.marketPriceVnd, form.refurbCostVnd, form.targetMarginVnd]
  )
  const createChecklistRepairSum = useMemo(
    () => form.categories.reduce((sum, c) => sum + (Number(c.estimatedRepairVnd) || 0), 0),
    [form.categories]
  )

  const handleCategoryChange = (code, field, value) => {
    setForm(prev => ({
      ...prev,
      categories: prev.categories.map(c => {
        if (c.categoryCode !== code) return c
        if (field === 'score') {
          const clamped = Math.max(0, Math.min(c.maxPoints, Number(value) || 0))
          return { ...c, score: clamped }
        }
        return { ...c, [field]: value }
      })
    }))
  }

  const handleCreateSubmit = async (e) => {
    e.preventDefault()
    if (createBusy) return
    setCreateBusy(true)
    setCreateErr('')
    try {
      const r = await api.createTradeInAppraisal({
        plateNumber: form.plateNumber,
        modelName: form.modelName,
        brand: form.brand,
        modelYear: Number(form.modelYear) || 2022,
        mileageKm: Number(form.mileageKm) || 0,
        exteriorColor: form.exteriorColor,
        vin: form.vin,
        customerName: form.customerName,
        customerPhone: form.customerPhone,
        branchName: form.branchName,
        appraiserName: form.appraiserName,
        floodDamage: form.floodDamage,
        structuralFrameDamage: form.structuralFrameDamage,
        marketPriceVnd: Number(form.marketPriceVnd) || 0,
        refurbCostVnd: Number(form.refurbCostVnd) || 0,
        targetMarginVnd: Number(form.targetMarginVnd) || 0,
        note: form.note,
        categories: form.categories.map(c => ({
          categoryCode: c.categoryCode,
          score: Number(c.score) || 0,
          findings: c.findings,
          estimatedRepairVnd: Number(c.estimatedRepairVnd) || 0
        }))
      })
      notify(!r.data?.warning, r.data?.message || 'Đã lưu hồ sơ thẩm định 160 điểm.')
      setCreateOpen(false)
      setForm(makeDefaultCreateForm())
      await Promise.all([loadAppraisals(), loadSummary()])
    } catch (ex) {
      setCreateErr(ex.message)
    } finally {
      setCreateBusy(false)
    }
  }

  const handleApproveOffer = async () => {
    if (!detailItem || approveBusy) return
    setApproveBusy(true)
    setApproveErr('')
    try {
      const r = await api.approveTradeInOffer(detailItem.id, {
        approvedOfferVnd: Number(approveOfferVnd) || 0,
        executiveOverride: approveOverride,
        overrideReason: approveOverrideReason,
        note: approveNote
      })
      notify(true, r.data?.message || 'Đã phê duyệt giá thu mua.')
      setDetailItem(r.data?.appraisal || detailItem)
      await Promise.all([loadAppraisals(), loadSummary()])
      const auditRes = await api.tradeInAudit(detailItem.id)
      setAuditDrawer({
        open: true,
        title: `Lịch sử kiểm toán · ${detailItem.appraisalCode}`,
        subtitle: `${detailItem.plateNumber} · ${detailItem.modelName}`,
        entries: auditRes.data?.entries || (r.data?.auditEntry ? [r.data.auditEntry] : [])
      })
    } catch (ex) {
      setApproveErr(ex.message)
      notify(false, ex.message)
    } finally {
      setApproveBusy(false)
    }
  }

  const handleOffsetContract = async (e) => {
    e.preventDefault()
    if (!offsetTarget || offsetBusy) return
    setOffsetBusy(true)
    setOffsetErr('')
    try {
      const r = await api.offsetTradeInContract(offsetTarget.id, {
        contractCode: offsetContractCode,
        newCarModelName: offsetNewCarModel,
        newCarPriceVnd: Number(offsetNewCarPrice) || 0,
        contractOffsetVnd: Number(offsetAmountVnd) || offsetTarget.approvedOfferVnd,
        note: offsetNote
      })
      notify(true, r.data?.message || 'Đã cấn trừ thành công vào hợp đồng xe mới.')
      const updated = r.data?.appraisal
      setOffsetTarget(null)
      if (detailItem && detailItem.id === offsetTarget.id && updated) {
        setDetailItem(updated)
      }
      await Promise.all([loadAppraisals(), loadSummary()])
      const auditRes = await api.tradeInAudit(offsetTarget.id)
      setAuditDrawer({
        open: true,
        title: `Biên bản Cấn trừ HĐ · ${offsetTarget.appraisalCode}`,
        subtitle: `HĐ xe mới ${offsetContractCode} · ${offsetTarget.plateNumber}`,
        entries: auditRes.data?.entries || (r.data?.auditEntry ? [r.data.auditEntry] : [])
      })
    } catch (ex) {
      setOffsetErr(ex.message)
    } finally {
      setOffsetBusy(false)
    }
  }

  const handleBatchApprove = async () => {
    if (selectedIds.length === 0 || batchBusy) return
    setBatchBusy(true)
    try {
      const r = await api.batchApproveTradeIn({
        ids: selectedIds,
        note: `Duyệt giá thu mua hàng loạt ${selectedIds.length} hồ sơ đạt chuẩn theo giá đề xuất 160 điểm`
      })
      notify(true, r.data?.message || 'Đã duyệt giá thu mua hàng loạt.')
      setSelectedIds([])
      await Promise.all([loadAppraisals(), loadSummary()])
      if (Array.isArray(r.data?.auditEntries) && r.data.auditEntries.length > 0) {
        setAuditDrawer({
          open: true,
          title: `Biên bản Diff Duyệt giá Hàng loạt (${r.data.updatedCount} xe)`,
          subtitle: `Tổng giá trị duyệt thu mua: ${fmtMoney(r.data.totalApprovedVnd)}`,
          entries: r.data.auditEntries
        })
      }
    } catch (ex) {
      notify(false, ex.message)
    } finally {
      setBatchBusy(false)
    }
  }

  // 5 KPI cards matching requirements
  const kpiItems = useMemo(() => {
    const s = summary || {}
    return [
      {
        key: 'total',
        label: 'Tổng hồ sơ thẩm định 160 điểm',
        value: `${s.totalAppraisals ?? 0} xe`,
        delta: `Điểm TB ${s.avgScore160 ?? 0}/160`,
        deltaType: 'up',
        tone: 'brand',
        subtext: `${s.redFlagCount ?? 0} xe cảnh báo đỏ khung gầm/ngập nước`,
        active: !statusFilter && !gradeFilter,
        onClick: () => { setStatusFilter(''); setGradeFilter('') }
      },
      {
        key: 'pending',
        label: 'Chờ duyệt giá thu mua',
        value: `${s.pendingApprovalCount ?? 0} hồ sơ`,
        delta: `${s.approvedCount ?? 0} đã duyệt chờ cấn trừ`,
        deltaType: (s.pendingApprovalCount ?? 0) > 0 ? 'down' : 'up',
        tone: 'warning',
        subtext: 'Bấm để lọc danh sách chờ Quản lý chốt giá',
        active: statusFilter === 'PendingApproval',
        onClick: () => { setStatusFilter('PendingApproval'); setGradeFilter('') }
      },
      {
        key: 'offset',
        label: 'Đã cấn trừ hợp đồng xe mới',
        value: `${s.offsetAppliedCount ?? 0} hợp đồng`,
        delta: fmtCompactVnd(s.totalContractOffsetVnd),
        deltaType: 'up',
        tone: 'success',
        subtext: 'Cấn trừ trực tiếp vào tiền đặt cọc/đối ứng HĐ xe mới',
        active: statusFilter === 'OffsetApplied',
        onClick: () => { setStatusFilter('OffsetApplied'); setGradeFilter('') }
      },
      {
        key: 'value',
        label: 'Tổng giá trị thu mua đã duyệt',
        value: fmtCompactVnd(s.totalAcquisitionValueVnd),
        delta: `Danh mục ${fmtCompactVnd(s.totalRecommendedPipelineVnd)}`,
        deltaType: 'up',
        tone: 'info',
        subtext: 'Bao gồm hồ sơ Đã duyệt & Đã cấn trừ hợp đồng',
        onClick: () => { setStatusFilter('Approved'); setGradeFilter('') }
      },
      {
        key: 'qualified',
        label: 'Tỷ lệ xe đạt chuẩn ≥135/160',
        value: `${s.qualifiedRatePct ?? 0}%`,
        delta: `${s.qualifiedCount ?? 0}/${s.totalAppraisals ?? 0} xe Hạng A-B`,
        deltaType: (s.qualifiedRatePct ?? 0) >= 60 ? 'up' : 'down',
        tone: (s.qualifiedRatePct ?? 0) >= 60 ? 'success' : 'warning',
        subtext: 'Loại trừ xe ngập nước & đâm đụng kết cấu khung gầm',
        active: gradeFilter === 'A',
        onClick: () => { setStatusFilter(''); setGradeFilter('A') }
      }
    ]
  }, [summary, statusFilter, gradeFilter])

  const savedViews = useMemo(() => [
    { id: 'ti_pending', name: 'Chờ duyệt giá thu mua', filters: { status: 'PendingApproval', grade: '' }, isPinned: true, count: statusCounts.PendingApproval },
    { id: 'ti_approved', name: 'Sẵn sàng cấn trừ HĐ xe mới', filters: { status: 'Approved', grade: '' }, isPinned: true, count: statusCounts.Approved },
    { id: 'ti_offset', name: 'Đã cấn trừ hợp đồng', filters: { status: 'OffsetApplied', grade: '' }, isPinned: true, count: statusCounts.OffsetApplied },
    { id: 'ti_grade_a', name: 'Xe xuất sắc Hạng A (≥145đ)', filters: { status: '', grade: 'A' }, isPinned: false, count: gradeCounts.A },
    { id: 'ti_reject', name: 'Cảnh báo đỏ / Reject', filters: { status: '', grade: 'Reject' }, isPinned: false, count: gradeCounts.Reject }
  ], [statusCounts, gradeCounts])

  const offsetRemainingPreview = useMemo(
    () => Math.max(0, (Number(offsetNewCarPrice) || 0) - (Number(offsetAmountVnd) || 0)),
    [offsetNewCarPrice, offsetAmountVnd]
  )

  return (
    <div data-no-row-detail="true" style={{ maxWidth: '100%', minWidth: 0 }}>
      <div className="toolbar" style={{ marginBottom: 12 }}>
        <div style={{ minWidth: 0 }}>
          <h1 style={{ margin: 0 }}>Thu cũ Đổi mới (160 điểm) &amp; Cấn trừ Hợp đồng Xe mới</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>
            Giám định xe đã qua sử dụng 6 hạng mục chuẩn 160 điểm, phát hiện cờ đỏ ngập nước/đâm đụng khung gầm, định giá thu mua theo thác nước và cấn trừ trực tiếp vào hợp đồng xe mới.
          </div>
        </div>
        <div className="sp" />
        <button
          type="button"
          className="btn sm"
          onClick={() => {
            setForm(makeDefaultCreateForm())
            setCreateErr('')
            setCreateOpen(true)
          }}
        >
          + Lập phiếu giám định 160 điểm
        </button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <VinaKpiStrip items={kpiItems} loading={loadingSummary && !summary} />

      <section style={{ marginTop: 12 }}>
        <VinaSavedViewsBar
          appCode="minishowroom"
          screenKey="trade-in-160-appraisal"
          currentFilters={{ status: statusFilter, grade: gradeFilter }}
          defaultViews={savedViews}
          onApplyView={(f) => {
            setStatusFilter(f.status || '')
            setGradeFilter(f.grade || '')
            setSelectedIds([])
          }}
          onResetFilters={() => {
            setStatusFilter('')
            setGradeFilter('')
            setQ('')
            setSelectedIds([])
          }}
        />

        <VinaListToolbar
          searchValue={q}
          onSearchChange={setQ}
          searchPlaceholder="Tìm mã hồ sơ, biển số, mẫu xe (CR-V, CX-5, VF8...), khách hàng, mã HĐ..."
          filters={[
            { key: 'all', label: 'Tất cả hồ sơ', active: !statusFilter, onClick: () => { setStatusFilter(''); setSelectedIds([]) } },
            { key: 'PendingApproval', label: 'Chờ duyệt giá', count: statusCounts.PendingApproval, active: statusFilter === 'PendingApproval', onClick: () => { setStatusFilter('PendingApproval'); setSelectedIds([]) } },
            { key: 'Approved', label: 'Đã duyệt giá', count: statusCounts.Approved, active: statusFilter === 'Approved', onClick: () => { setStatusFilter('Approved'); setSelectedIds([]) } },
            { key: 'OffsetApplied', label: 'Đã cấn trừ HĐ', count: statusCounts.OffsetApplied, active: statusFilter === 'OffsetApplied', onClick: () => { setStatusFilter('OffsetApplied'); setSelectedIds([]) } },
            { key: 'Rejected', label: 'Từ chối / Cờ đỏ', count: statusCounts.Rejected, active: statusFilter === 'Rejected', onClick: () => { setStatusFilter('Rejected'); setSelectedIds([]) } }
          ]}
          extra={
            <select
              aria-label="Lọc theo phân hạng chất lượng"
              value={gradeFilter}
              onChange={e => setGradeFilter(e.target.value)}
              style={{ maxWidth: 185, height: 34 }}
            >
              <option value="">Tất cả phân hạng</option>
              <option value="A">Hạng A (≥145đ)</option>
              <option value="B">Hạng B (135–144đ)</option>
              <option value="C">Hạng C (110–134đ)</option>
              <option value="Reject">Reject (Không đạt)</option>
            </select>
          }
          primaryAction={{
            label: selectedIds.length > 0 ? `Duyệt nhanh (${selectedIds.length})` : '+ Thẩm định 160 điểm',
            icon: selectedIds.length > 0 ? '✓' : '+',
            disabled: batchBusy,
            onClick: () => {
              if (selectedIds.length > 0) handleBatchApprove()
              else {
                setForm(makeDefaultCreateForm())
                setCreateErr('')
                setCreateOpen(true)
              }
            }
          }}
        />

        {loadingList ? (
          <VinaSkeletonTable rows={6} columns={8} />
        ) : items.length === 0 ? (
          <VinaEmptyState
            title="Không tìm thấy hồ sơ thẩm định xe cũ phù hợp"
            description="Thử xóa từ khóa tìm kiếm, đặt lại bộ lọc hoặc lập phiếu giám định 160 điểm mới cho khách đổi xe."
            action={{
              label: 'Đặt lại bộ lọc',
              onClick: () => { setQ(''); setStatusFilter(''); setGradeFilter('') }
            }}
          />
        ) : (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th style={{ width: 34 }}>
                    <input
                      type="checkbox"
                      aria-label="Chọn tất cả hồ sơ đủ điều kiện duyệt giá"
                      checked={approvableItems.length > 0 && selectedIds.length === approvableItems.length}
                      onChange={toggleSelectAllApprovable}
                    />
                  </th>
                  <th>Mã hồ sơ &amp; Xe cũ</th>
                  <th>Khách hàng &amp; Giám định viên</th>
                  <th>Điểm 160 &amp; Hạng</th>
                  <th className="right">Thị trường / Dọn xe</th>
                  <th className="right">Đề xuất / Giá duyệt</th>
                  <th>Trạng thái &amp; Cấn trừ HĐ</th>
                  <th className="right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {items.map(a => {
                  const checked = selectedIds.includes(a.id)
                  const stMeta = STATUS_META[a.status] || { text: a.statusLabel, css: 'secondary' }
                  const grMeta = GRADE_META[a.grade] || { text: a.grade, css: 'secondary' }
                  return (
                    <tr
                      key={a.id}
                      style={a.hasRedFlag ? { background: '#fef2f2' } : (checked ? { background: '#f0fdf4' } : undefined)}
                    >
                      <td>
                        <input
                          type="checkbox"
                          aria-label={`Chọn hồ sơ ${a.appraisalCode}`}
                          disabled={!a.canApprove}
                          checked={checked}
                          onChange={() => toggleSelectRow(a.id)}
                        />
                      </td>
                      <td>
                        <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
                          <strong style={{ fontFamily: 'ui-monospace, monospace', fontSize: 12.5 }}>{a.appraisalCode}</strong>
                          <Badge text={a.plateNumber} css="secondary" />
                        </div>
                        <div style={{ fontWeight: 700, marginTop: 2 }}>{a.modelName} ({a.modelYear})</div>
                        <div className="muted" style={{ fontSize: 11.5 }}>
                          {fmtKm(a.mileageKm)} · {a.exteriorColor} · VIN {a.vin}
                        </div>
                      </td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{a.customerName}</div>
                        <div className="muted" style={{ fontSize: 11.5 }}>{a.customerPhone} · {a.branchName}</div>
                        <div className="muted" style={{ fontSize: 11 }}>GĐV: {a.appraiserName}</div>
                      </td>
                      <td>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                          <strong className="tabular-nums" style={{ fontSize: 14, color: a.qualified135 ? '#15803d' : (a.hasRedFlag ? '#dc2626' : '#b45309') }}>
                            {a.totalScore}/160
                          </strong>
                          <Badge text={grMeta.text} css={grMeta.css} />
                        </div>
                        <div style={{ width: 112, height: 6, background: '#e2e8f0', borderRadius: 999, marginTop: 5, overflow: 'hidden' }}>
                          <div
                            style={{
                              width: `${Math.min(100, Math.round(a.totalScore / 160 * 100))}%`,
                              height: '100%',
                              background: a.hasRedFlag ? '#dc2626' : (a.totalScore >= 135 ? '#16a34a' : '#f59e0b')
                            }}
                          />
                        </div>
                        {a.hasRedFlag && (
                          <div style={{ marginTop: 4 }}>
                            <Badge
                              text={a.floodDamage && a.structuralFrameDamage ? 'CỜ ĐỎ: NGẬP NƯỚC + KHUNG GẦM' : a.floodDamage ? 'CỜ ĐỎ: NGẬP NƯỚC' : 'CỜ ĐỎ: ĐÂM ĐỤNG KHUNG GẦM'}
                              css="danger"
                            />
                          </div>
                        )}
                      </td>
                      <td className="right tabular-nums">
                        <div style={{ fontWeight: 600 }}>{fmtMoney(a.marketPriceVnd)}</div>
                        <div className="muted" style={{ fontSize: 11.5 }}>
                          Dọn xe: -{fmtCompactVnd(a.refurbCostVnd)} · Biên: -{fmtCompactVnd(a.targetMarginVnd)}
                        </div>
                      </td>
                      <td className="right tabular-nums">
                        <div style={{ fontWeight: 700, color: '#0369a1' }}>
                          {fmtMoney(a.recommendedOfferVnd)}
                        </div>
                        {a.approvedOfferVnd > 0 ? (
                          <div style={{ fontSize: 11.5, fontWeight: 700, color: '#15803d' }}>
                            Đã duyệt: {fmtMoney(a.approvedOfferVnd)}
                            {a.executiveOverride ? ' (Ngoại lệ GĐ)' : ''}
                          </div>
                        ) : (
                          <div className="muted" style={{ fontSize: 11.5 }}>Chưa duyệt giá cuối</div>
                        )}
                      </td>
                      <td>
                        <Badge text={stMeta.text} css={stMeta.css} />
                        {a.status === 'OffsetApplied' && a.linkedContractCode && (
                          <div style={{ marginTop: 4, fontSize: 11.5 }}>
                            <div style={{ fontWeight: 700, color: '#166534' }}>HĐ: {a.linkedContractCode}</div>
                            <div className="muted">{a.newCarModelName}</div>
                            <div className="tabular-nums" style={{ color: '#0f172a' }}>
                              Cấn trừ {fmtCompactVnd(a.contractOffsetVnd)} · Còn thu <strong>{fmtCompactVnd(a.remainingCashDueVnd)}</strong>
                            </div>
                          </div>
                        )}
                        <div className="muted" style={{ fontSize: 11, marginTop: 3 }}>
                          {a.updatedBy} · {fmtDateTime(a.updatedAtUtc)}
                        </div>
                      </td>
                      <td className="right">
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 5, alignItems: 'flex-end' }}>
                          <button
                            type="button"
                            className="btn xs"
                            onClick={() => openDetail(a)}
                          >
                            {a.status === 'PendingApproval' ? 'Chi tiết 160đ & Duyệt giá' : 'Xem 160 điểm'}
                          </button>
                          {a.canOffset && (
                            <button
                              type="button"
                              className="btn xs"
                              style={{ background: '#0f766e', borderColor: '#0f766e' }}
                              onClick={() => openOffsetModal(a)}
                            >
                              Cấn trừ vào HĐ xe mới
                            </button>
                          )}
                          <button
                            type="button"
                            className="btn xs ghost"
                            onClick={() => openAuditDrawer(a)}
                          >
                            Lịch sử Diff ({a.auditCount || 1})
                          </button>
                        </div>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        )}

        <VinaFloatingBulkBar
          selectedCount={selectedIds.length}
          totalCount={approvableItems.length}
          unitLabel="hồ sơ thẩm định chờ duyệt"
          onSelectAll={() => setSelectedIds(approvableItems.map(a => a.id))}
          onClearSelection={() => setSelectedIds([])}
          actions={[
            {
              key: 'batch-approve',
              label: 'Duyệt giá thu mua hàng loạt',
              variant: 'primary',
              loading: batchBusy,
              loadingLabel: 'Đang duyệt hàng loạt...',
              onClick: handleBatchApprove
            }
          ]}
        />
      </section>

      {/* ═══════════════════════ CREATE 160-POINT APPRAISAL MODAL ═══════════════════════ */}
      {createOpen && (
        <Modal
          title="Lập phiếu Giám định Thu cũ Đổi mới 160 Điểm"
          wide={true}
          onClose={() => setCreateOpen(false)}
        >
          <form onSubmit={handleCreateSubmit}>
            {createErr && <Flash msg={{ ok: false, text: createErr }} />}

            <div className="grid-3" style={{ marginBottom: 12 }}>
              <div>
                <label>Biển số xe cũ *</label>
                <input
                  required
                  placeholder="VD: 30H-889.22"
                  value={form.plateNumber}
                  onChange={e => setForm(f => ({ ...f, plateNumber: e.target.value }))}
                />
              </div>
              <div>
                <label>Tên mẫu xe &amp; phiên bản *</label>
                <input
                  required
                  placeholder="VD: Honda CR-V 1.5L Sensing"
                  value={form.modelName}
                  onChange={e => setForm(f => ({ ...f, modelName: e.target.value }))}
                />
              </div>
              <div>
                <label>Hãng xe</label>
                <input
                  placeholder="Honda / Toyota / Mazda..."
                  value={form.brand}
                  onChange={e => setForm(f => ({ ...f, brand: e.target.value }))}
                />
              </div>
              <div>
                <label>Năm sản xuất</label>
                <input
                  type="number"
                  min="2005"
                  max="2027"
                  value={form.modelYear}
                  onChange={e => setForm(f => ({ ...f, modelYear: Number(e.target.value) || 2022 }))}
                />
              </div>
              <div>
                <label>Số ODO (km)</label>
                <input
                  type="number"
                  min="0"
                  step="1000"
                  value={form.mileageKm}
                  onChange={e => setForm(f => ({ ...f, mileageKm: Number(e.target.value) || 0 }))}
                />
              </div>
              <div>
                <label>Màu ngoại thất</label>
                <input
                  value={form.exteriorColor}
                  onChange={e => setForm(f => ({ ...f, exteriorColor: e.target.value }))}
                />
              </div>
              <div>
                <label>Tên khách hàng</label>
                <input
                  placeholder="Nguyễn Văn A"
                  value={form.customerName}
                  onChange={e => setForm(f => ({ ...f, customerName: e.target.value }))}
                />
              </div>
              <div>
                <label>Số điện thoại</label>
                <input
                  placeholder="0909123456"
                  value={form.customerPhone}
                  onChange={e => setForm(f => ({ ...f, customerPhone: e.target.value }))}
                />
              </div>
              <div>
                <label>Chi nhánh tiếp nhận</label>
                <input
                  value={form.branchName}
                  onChange={e => setForm(f => ({ ...f, branchName: e.target.value }))}
                />
              </div>
            </div>

            {/* Red-Flag Detector */}
            <div
              style={{
                padding: '10px 12px',
                borderRadius: 10,
                marginBottom: 12,
                border: `1px solid ${(form.floodDamage || form.structuralFrameDamage) ? '#fca5a5' : '#cbd5e1'}`,
                background: (form.floodDamage || form.structuralFrameDamage) ? '#fef2f2' : '#f8fafc'
              }}
            >
              <div style={{ fontWeight: 700, fontSize: 13, marginBottom: 6, color: (form.floodDamage || form.structuralFrameDamage) ? '#991b1b' : '#0f172a' }}>
                Bộ phát hiện Cờ đỏ An toàn (Tự động khóa hạng Reject nếu vi phạm)
              </div>
              <div style={{ display: 'flex', gap: 16, flexWrap: 'wrap' }}>
                <label style={{ display: 'flex', alignItems: 'center', gap: 6, margin: 0, cursor: 'pointer', fontWeight: 600, color: form.floodDamage ? '#b91c1c' : 'inherit' }}>
                  <input
                    type="checkbox"
                    checked={form.floodDamage}
                    onChange={e => setForm(f => ({ ...f, floodDamage: e.target.checked }))}
                  />
                  Phát hiện dấu hiệu NGẬP NƯỚC / THỦY KÍCH
                </label>
                <label style={{ display: 'flex', alignItems: 'center', gap: 6, margin: 0, cursor: 'pointer', fontWeight: 600, color: form.structuralFrameDamage ? '#b91c1c' : 'inherit' }}>
                  <input
                    type="checkbox"
                    checked={form.structuralFrameDamage}
                    onChange={e => setForm(f => ({ ...f, structuralFrameDamage: e.target.checked }))}
                  />
                  Phát hiện ĐÂM ĐỤNG ẢNH HƯỞNG KHUNG GẦM KẾT CẤU
                </label>
              </div>
              {(form.floodDamage || form.structuralFrameDamage) && (
                <div style={{ marginTop: 6, fontSize: 12.5, color: '#991b1b', fontWeight: 600 }}>
                  ⛔ CẢNH BÁO ĐỎ: Hồ sơ sẽ tự động bị khóa về hạng Reject (không đạt chuẩn thu mua) bất kể tổng điểm 160 hạng mục!
                </div>
              )}
            </div>

            {/* 6-Category 160-Point Interactive Sliders */}
            <div className="card" style={{ marginBottom: 12 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 10 }}>
                <h3 style={{ margin: 0 }}>Bảng chấm 6 hạng mục Chuẩn Đại lý (Tổng 160 điểm)</h3>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <strong className="tabular-nums" style={{ fontSize: 15 }}>
                    {createTotalScore} / 160 điểm
                  </strong>
                  <Badge text={GRADE_META[createGrade]?.text || createGrade} css={GRADE_META[createGrade]?.css || 'secondary'} />
                </div>
              </div>

              <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                {form.categories.map((cat, idx) => (
                  <div
                    key={cat.categoryCode}
                    style={{
                      padding: '8px 10px',
                      borderRadius: 8,
                      border: '1px solid var(--line)',
                      background: '#fff'
                    }}
                  >
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 6 }}>
                      <div style={{ fontWeight: 600, fontSize: 13 }}>
                        {idx + 1}. {cat.name}
                      </div>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                        <input
                          type="number"
                          min="0"
                          max={cat.maxPoints}
                          value={cat.score}
                          onChange={e => handleCategoryChange(cat.categoryCode, 'score', e.target.value)}
                          style={{ width: 64, textAlign: 'right', padding: '4px 6px' }}
                        />
                        <span className="muted tabular-nums" style={{ fontSize: 12 }}>/ {cat.maxPoints} đ</span>
                      </div>
                    </div>
                    <input
                      type="range"
                      min="0"
                      max={cat.maxPoints}
                      value={cat.score}
                      onChange={e => handleCategoryChange(cat.categoryCode, 'score', e.target.value)}
                      style={{ width: '100%', marginBottom: 6 }}
                    />
                    <div className="grid-2" style={{ gap: 8 }}>
                      <input
                        placeholder="Ghi nhận tình trạng thực tế..."
                        value={cat.findings}
                        onChange={e => handleCategoryChange(cat.categoryCode, 'findings', e.target.value)}
                      />
                      <input
                        type="number"
                        min="0"
                        step="500000"
                        placeholder="Dự toán dọn hạng mục (VNĐ)"
                        value={cat.estimatedRepairVnd}
                        onChange={e => handleCategoryChange(cat.categoryCode, 'estimatedRepairVnd', Number(e.target.value) || 0)}
                      />
                    </div>
                  </div>
                ))}
              </div>
            </div>

            {/* Real-time Price Recommendation Waterfall */}
            <div className="card" style={{ marginBottom: 12 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 10 }}>
                <h3 style={{ margin: 0 }}>Thác nước Định giá Thu mua Real-time</h3>
                {createChecklistRepairSum > 0 && (
                  <button
                    type="button"
                    className="btn xs ghost"
                    onClick={() => setForm(f => ({ ...f, refurbCostVnd: createChecklistRepairSum }))}
                  >
                    Áp dụng tổng chi phí dọn ({fmtCompactVnd(createChecklistRepairSum)})
                  </button>
                )}
              </div>

              <div className="grid-3" style={{ marginBottom: 12 }}>
                <div>
                  <label>Giá thị trường tham chiếu (VNĐ) *</label>
                  <input
                    type="number"
                    required
                    min="10000000"
                    step="5000000"
                    value={form.marketPriceVnd}
                    onChange={e => setForm(f => ({ ...f, marketPriceVnd: Number(e.target.value) || 0 }))}
                  />
                </div>
                <div>
                  <label>Chi phí dọn xe dự kiến (VNĐ)</label>
                  <input
                    type="number"
                    min="0"
                    step="1000000"
                    value={form.refurbCostVnd}
                    onChange={e => setForm(f => ({ ...f, refurbCostVnd: Number(e.target.value) || 0 }))}
                  />
                </div>
                <div>
                  <label>Biên lợi nhuận mục tiêu (VNĐ)</label>
                  <input
                    type="number"
                    min="0"
                    step="1000000"
                    value={form.targetMarginVnd}
                    onChange={e => setForm(f => ({ ...f, targetMarginVnd: Number(e.target.value) || 0 }))}
                  />
                </div>
              </div>

              <div
                style={{
                  display: 'flex',
                  flexWrap: 'wrap',
                  gap: 8,
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  padding: '10px 12px',
                  borderRadius: 10,
                  background: '#f0f9ff',
                  border: '1px solid #bae6fd'
                }}
              >
                <div style={{ fontSize: 12.5, color: '#0c4a6e' }}>
                  <strong>{fmtMoney(form.marketPriceVnd)}</strong> (Thị trường) − <strong>{fmtMoney(form.refurbCostVnd)}</strong> (Dọn xe) − <strong>{fmtMoney(form.targetMarginVnd)}</strong> (Biên LN)
                </div>
                <div className="tabular-nums" style={{ fontSize: 16, fontWeight: 800, color: '#0369a1' }}>
                  = Giá đề xuất: {fmtMoney(createRecommendedOffer)}
                </div>
              </div>
            </div>

            <div style={{ marginBottom: 12 }}>
              <label>Ghi chú giám định viên</label>
              <input
                placeholder="Ghi chú tổng quan về lịch sử xe, hồ sơ pháp lý hoặc nhu cầu đổi xe mới..."
                value={form.note}
                onChange={e => setForm(f => ({ ...f, note: e.target.value }))}
              />
            </div>

            <div className="actions" style={{ justifyContent: 'flex-end' }}>
              <button type="button" className="btn gray sm" onClick={() => setCreateOpen(false)}>Hủy</button>
              <button type="submit" className="btn sm" disabled={createBusy}>
                {createBusy ? 'Đang lưu hồ sơ...' : 'Lưu phiếu giám định 160 điểm'}
              </button>
            </div>
          </form>
        </Modal>
      )}

      {/* ═══════════════════════ DETAIL, 160-POINT MATRIX & APPROVE MODAL ═══════════════════════ */}
      {detailItem && (
        <Modal
          title={`Hồ sơ Thẩm định 160 điểm · ${detailItem.appraisalCode} (${detailItem.plateNumber})`}
          wide={true}
          onClose={() => setDetailItem(null)}
        >
          {detailLoading && <div className="muted" style={{ marginBottom: 8 }}>Đang tải chi tiết 6 hạng mục...</div>}

          <div style={{ display: 'flex', justifyContent: 'space-between', gap: 10, flexWrap: 'wrap', marginBottom: 12 }}>
            <div>
              <div style={{ fontSize: 15, fontWeight: 700 }}>
                {detailItem.modelName} ({detailItem.modelYear}) · {detailItem.exteriorColor}
              </div>
              <div className="muted" style={{ fontSize: 12 }}>
                VIN: {detailItem.vin} · ODO: {fmtKm(detailItem.mileageKm)} · KH: {detailItem.customerName} ({detailItem.customerPhone}) · {detailItem.branchName}
              </div>
            </div>
            <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
              <Badge text={`${detailItem.totalScore}/160 điểm`} css={detailItem.qualified135 ? 'success' : 'warning'} />
              <Badge text={GRADE_META[detailItem.grade]?.text || detailItem.grade} css={GRADE_META[detailItem.grade]?.css || 'secondary'} />
              <Badge text={STATUS_META[detailItem.status]?.text || detailItem.statusLabel} css={STATUS_META[detailItem.status]?.css || 'secondary'} />
            </div>
          </div>

          {detailItem.redFlagWarning && (
            <div
              role="alert"
              style={{
                padding: '10px 12px',
                borderRadius: 10,
                marginBottom: 12,
                background: '#fef2f2',
                border: '1px solid #fca5a5',
                color: '#991b1b',
                fontWeight: 600,
                fontSize: 12.5
              }}
            >
              ⛔ {detailItem.redFlagWarning}
            </div>
          )}

          {/* 6-Category Scoring Matrix */}
          <div className="card" style={{ marginBottom: 12 }}>
            <h3 style={{ marginBottom: 8 }}>Chi tiết Ma trận 6 Hạng mục Kiểm định (160 điểm)</h3>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              {(detailItem.checklistItems || []).map((c, idx) => {
                const pct = c.maxPoints > 0 ? Math.round((c.score / c.maxPoints) * 100) : 0
                return (
                  <div key={c.categoryCode || idx} style={{ paddingBottom: 7, borderBottom: '1px dashed var(--line)' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, flexWrap: 'wrap' }}>
                      <strong style={{ fontSize: 13 }}>{idx + 1}. {c.categoryName}</strong>
                      <div className="tabular-nums" style={{ fontSize: 12.5, fontWeight: 700, color: pct >= 85 ? '#15803d' : (pct >= 70 ? '#b45309' : '#dc2626') }}>
                        {c.score} / {c.maxPoints} điểm ({pct}%)
                        {c.estimatedRepairVnd > 0 && <span className="muted" style={{ fontWeight: 500 }}> · Dọn: {fmtCompactVnd(c.estimatedRepairVnd)}</span>}
                      </div>
                    </div>
                    <div style={{ height: 7, background: '#f1f5f9', borderRadius: 999, margin: '4px 0', overflow: 'hidden' }}>
                      <div style={{ width: `${pct}%`, height: '100%', background: pct >= 85 ? '#16a34a' : (pct >= 70 ? '#f59e0b' : '#dc2626') }} />
                    </div>
                    <div className="muted" style={{ fontSize: 12 }}>{c.findings}</div>
                  </div>
                )
              })}
            </div>
          </div>

          {/* Price Recommendation Waterfall */}
          <div className="card" style={{ marginBottom: 12 }}>
            <h3 style={{ marginBottom: 8 }}>Thác nước Định giá Thu mua</h3>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 7 }}>
              {(detailItem.priceWaterfall || []).map(step => {
                const base = Math.max(detailItem.marketPriceVnd || 1, 1)
                const pct = Math.max(4, Math.min(100, Math.round(Math.abs(step.amountVnd) / base * 100)))
                const color = step.type === 'result' ? '#0284c7' : (step.type === 'cost' ? '#f97316' : '#1e293b')
                return (
                  <div
                    key={step.key}
                    style={{
                      display: 'flex',
                      justifyContent: 'space-between',
                      alignItems: 'center',
                      gap: 10,
                      flexWrap: 'wrap',
                      paddingTop: step.type === 'result' ? 6 : 0,
                      borderTop: step.type === 'result' ? '1px dashed var(--line)' : 'none'
                    }}
                  >
                    <div style={{ flex: '1 1 180px', fontSize: 12.5, fontWeight: step.type === 'result' ? 700 : 500 }}>{step.label}</div>
                    <div style={{ flex: '1 1 120px', height: 10, background: '#f1f5f9', borderRadius: 999, overflow: 'hidden' }}>
                      <div style={{ width: `${pct}%`, height: '100%', background: color, borderRadius: 999 }} />
                    </div>
                    <div className="right tabular-nums" style={{ flex: '0 0 135px', fontWeight: 700, fontSize: 12.5, color: step.amountVnd < 0 ? '#dc2626' : (step.type === 'result' ? '#0369a1' : '#0f172a') }}>
                      {step.amountVnd < 0 ? `-${fmtMoney(Math.abs(step.amountVnd))}` : fmtMoney(step.amountVnd)}
                    </div>
                  </div>
                )
              })}
            </div>
          </div>

          {/* Linked Contract Offset Summary if applied */}
          {detailItem.status === 'OffsetApplied' && (
            <div
              style={{
                padding: '12px 14px',
                borderRadius: 10,
                background: '#f0fdf4',
                border: '1px solid #86efac',
                marginBottom: 12
              }}
            >
              <div style={{ fontWeight: 700, color: '#166534', marginBottom: 4 }}>
                ✅ Đã cấn trừ vào Hợp đồng xe mới {detailItem.linkedContractCode}
              </div>
              <div className="grid-3" style={{ gap: 8, fontSize: 12.5 }}>
                <div>Xe mới: <strong>{detailItem.newCarModelName}</strong> ({fmtMoney(detailItem.newCarPriceVnd)})</div>
                <div>Cấn trừ xe cũ: <strong style={{ color: '#15803d' }}>-{fmtMoney(detailItem.contractOffsetVnd)}</strong></div>
                <div>Còn phải thanh toán: <strong style={{ color: '#0f172a' }}>{fmtMoney(detailItem.remainingCashDueVnd)}</strong></div>
              </div>
            </div>
          )}

          {/* Manager Offer Approval Form */}
          {detailItem.status !== 'OffsetApplied' && (
            <div className="card" style={{ marginBottom: 0 }}>
              <h3 style={{ marginBottom: 8 }}>Phê duyệt Giá thu mua (Kiểm soát Trần thị trường)</h3>
              {approveErr && <Flash msg={{ ok: false, text: approveErr }} />}

              <div className="grid-2" style={{ marginBottom: 10 }}>
                <div>
                  <label>Giá thu mua phê duyệt cuối cùng (VNĐ)</label>
                  <input
                    type="number"
                    step="1000000"
                    min="0"
                    value={approveOfferVnd}
                    onChange={e => setApproveOfferVnd(Number(e.target.value) || 0)}
                  />
                  <div className="muted" style={{ fontSize: 11.5, marginTop: 3 }}>
                    Trần giá thị trường: <strong>{fmtMoney(detailItem.marketPriceVnd)}</strong> · Đề xuất chuẩn: <strong>{fmtMoney(detailItem.recommendedOfferVnd)}</strong>
                  </div>
                </div>
                <div>
                  <label>Ghi chú phê duyệt</label>
                  <input
                    placeholder="Lý do chốt giá thu mua..."
                    value={approveNote}
                    onChange={e => setApproveNote(e.target.value)}
                  />
                </div>
              </div>

              {(approveOfferVnd > detailItem.marketPriceVnd || detailItem.hasRedFlag) && (
                <div
                  style={{
                    padding: '9px 11px',
                    borderRadius: 8,
                    background: '#fff7ed',
                    border: '1px solid #fdba74',
                    marginBottom: 10,
                    fontSize: 12.5
                  }}
                >
                  <div style={{ fontWeight: 700, color: '#9a3412', marginBottom: 5 }}>
                    {approveOfferVnd > detailItem.marketPriceVnd
                      ? `⚠ Giá duyệt (${fmtMoney(approveOfferVnd)}) đang vượt trần thị trường (${fmtMoney(detailItem.marketPriceVnd)}). Hệ thống sẽ chặn HTTP 400 nếu không bật duyệt ngoại lệ Giám đốc.`
                      : '⚠ Xe có cờ đỏ khung gầm/ngập nước. Cần duyệt ngoại lệ Giám đốc nếu vẫn thu mua thanh lý.'}
                  </div>
                  <label style={{ display: 'flex', alignItems: 'center', gap: 6, margin: '4px 0', cursor: 'pointer', fontWeight: 600 }}>
                    <input
                      type="checkbox"
                      checked={approveOverride}
                      onChange={e => setApproveOverride(e.target.checked)}
                    />
                    Bật quyền Giám đốc duyệt ngoại lệ (Executive Override)
                  </label>
                  {approveOverride && (
                    <input
                      style={{ marginTop: 6 }}
                      placeholder="Nhập lý do duyệt ngoại lệ Giám đốc..."
                      value={approveOverrideReason}
                      onChange={e => setApproveOverrideReason(e.target.value)}
                    />
                  )}
                </div>
              )}

              <div className="actions" style={{ justifyContent: 'space-between', flexWrap: 'wrap' }}>
                <button
                  type="button"
                  className="btn ghost sm"
                  onClick={() => openAuditDrawer(detailItem)}
                >
                  Xem lịch sử Diff ({detailItem.auditCount || 1})
                </button>
                <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                  {detailItem.canOffset && (
                    <button
                      type="button"
                      className="btn sm"
                      style={{ background: '#0f766e', borderColor: '#0f766e' }}
                      onClick={() => openOffsetModal(detailItem)}
                    >
                      Cấn trừ vào HĐ xe mới
                    </button>
                  )}
                  <button
                    type="button"
                    className="btn sm"
                    disabled={approveBusy}
                    onClick={handleApproveOffer}
                  >
                    {approveBusy ? 'Đang phê duyệt...' : 'Phê duyệt giá thu mua'}
                  </button>
                </div>
              </div>
            </div>
          )}
        </Modal>
      )}

      {/* ═══════════════════════ 1-CLICK CONTRACT OFFSET MODAL ═══════════════════════ */}
      {offsetTarget && (
        <Modal
          title={`Cấn trừ vào Hợp đồng Xe mới · ${offsetTarget.appraisalCode}`}
          onClose={() => setOffsetTarget(null)}
        >
          <form onSubmit={handleOffsetContract}>
            {offsetErr && <Flash msg={{ ok: false, text: offsetErr }} />}

            <div
              style={{
                padding: '10px 12px',
                borderRadius: 10,
                background: '#f8fafc',
                border: '1px solid var(--line)',
                marginBottom: 12,
                fontSize: 12.5
              }}
            >
              <div><strong>Xe cũ thu mua:</strong> {offsetTarget.modelName} ({offsetTarget.modelYear}) · Biển số <strong>{offsetTarget.plateNumber}</strong></div>
              <div><strong>Khách hàng:</strong> {offsetTarget.customerName} ({offsetTarget.customerPhone})</div>
              <div><strong>Giá thu mua đã duyệt:</strong> <strong style={{ color: '#15803d' }}>{fmtMoney(offsetTarget.approvedOfferVnd)}</strong></div>
            </div>

            <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginBottom: 12 }}>
              <div>
                <label>Mã Hợp đồng xe mới *</label>
                <input
                  required
                  placeholder="VD: HDX-2026-0148"
                  value={offsetContractCode}
                  onChange={e => setOffsetContractCode(e.target.value)}
                />
              </div>

              <div>
                <label>Chọn nhanh mẫu xe mới khách mua</label>
                <select
                  aria-label="Chọn mẫu xe mới"
                  value={offsetNewCarModel}
                  onChange={e => {
                    const name = e.target.value
                    setOffsetNewCarModel(name)
                    const preset = NEW_CAR_PRESETS.find(p => p.name === name)
                    if (preset) setOffsetNewCarPrice(preset.price)
                  }}
                >
                  {NEW_CAR_PRESETS.map(p => (
                    <option key={p.name} value={p.name}>{p.name} — {fmtMoney(p.price)}</option>
                  ))}
                </select>
              </div>

              <div className="grid-2">
                <div>
                  <label>Giá trị Hợp đồng xe mới (VNĐ) *</label>
                  <input
                    type="number"
                    required
                    min="100000000"
                    step="5000000"
                    value={offsetNewCarPrice}
                    onChange={e => setOffsetNewCarPrice(Number(e.target.value) || 0)}
                  />
                </div>
                <div>
                  <label>Số tiền cấn trừ từ xe cũ (VNĐ) *</label>
                  <input
                    type="number"
                    required
                    min="1000000"
                    max={offsetTarget.approvedOfferVnd}
                    step="1000000"
                    value={offsetAmountVnd}
                    onChange={e => setOffsetAmountVnd(Number(e.target.value) || 0)}
                  />
                </div>
              </div>

              <div>
                <label>Ghi chú chứng từ cấn trừ</label>
                <input
                  placeholder="Biên bản bàn giao xe cũ kèm phụ lục cấn trừ thanh toán đợt 1..."
                  value={offsetNote}
                  onChange={e => setOffsetNote(e.target.value)}
                />
              </div>
            </div>

            <div
              style={{
                padding: '11px 13px',
                borderRadius: 10,
                background: '#f0fdf4',
                border: '1px solid #86efac',
                marginBottom: 14
              }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 4 }}>
                <span>Giá trị Hợp đồng xe mới:</span>
                <strong className="tabular-nums">{fmtMoney(offsetNewCarPrice)}</strong>
              </div>
              <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 6, color: '#15803d' }}>
                <span>Cấn trừ trực tiếp xe cũ ({offsetTarget.plateNumber}):</span>
                <strong className="tabular-nums">-{fmtMoney(offsetAmountVnd)}</strong>
              </div>
              <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 14.5, fontWeight: 800, borderTop: '1px dashed #86efac', paddingTop: 6 }}>
                <span>Tiền mặt / Vay NH còn phải thanh toán:</span>
                <span className="tabular-nums" style={{ color: '#0f172a' }}>{fmtMoney(offsetRemainingPreview)}</span>
              </div>
            </div>

            <div className="actions" style={{ justifyContent: 'flex-end' }}>
              <button type="button" className="btn gray sm" onClick={() => setOffsetTarget(null)}>Hủy</button>
              <button type="submit" className="btn sm" disabled={offsetBusy}>
                {offsetBusy ? 'Đang hạch toán cấn trừ...' : 'Xác nhận Cấn trừ vào HĐ xe mới'}
              </button>
            </div>
          </form>
        </Modal>
      )}

      {/* ═══════════════════════ AUDIT DIFF DRAWER ═══════════════════════ */}
      <VinaAuditDiffDrawer
        open={auditDrawer.open}
        onClose={() => setAuditDrawer(prev => ({ ...prev, open: false }))}
        title={auditDrawer.title}
        subtitle={auditDrawer.subtitle}
        entries={auditDrawer.entries}
        fieldLabels={TRADEIN_AUDIT_LABELS}
        initialChangedOnly={false}
      />
    </div>
  )
}
