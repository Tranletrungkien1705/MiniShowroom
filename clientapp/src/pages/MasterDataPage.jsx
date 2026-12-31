import React, { useEffect, useState } from 'react'
import { api, fmtDate, fmtMoney } from '../api'
import { Badge, ConfirmModal, Field, Flash, InlineShowroomMediaBlock, Modal, Pagination, buildShowroomSvgDataUrl, loadShowroomMediaBundle, resolveShowroomThumb, saveShowroomMediaBundle } from '../components/Common'
import { useVinaPageExport } from '../vinacore-ui/components/VinaPageExportContext.jsx'
import './showroom-master-presentation.css'

const CONFIGS = {
  branches: {
    title: 'Chi nhánh Showroom 3S (Branches)',
    subtitle: 'Quản lý chi nhánh, kho bãi vùng miền, giám đốc chi nhánh và số khoang dịch vụ/giao xe.',
    columns: [
      { key: 'branchCode', title: 'Mã CN', render: r => <strong>{r.branchCode}</strong> },
      { key: 'branchName', title: 'Tên Showroom', render: r => <><strong>{r.branchName}</strong><div className="muted" style={{ fontSize: 11.5 }}>{r.address || '—'}</div></> },
      { key: 'region', title: 'Vùng / Tỉnh', render: r => `${r.region} · ${r.provinceCode}` },
      { key: 'manager', title: 'Giám đốc CN', render: r => <>{r.managerName || '—'}<div className="muted" style={{ fontSize: 11.5 }}>{r.phone || ''}</div></> },
      { key: 'bayCount', title: 'Khoang giao xe', align: 'right', render: r => r.bayCount },
      { key: 'isActive', title: 'Trạng thái', render: r => <Badge text={r.isActive ? 'Hoạt động' : 'Tạm đóng'} css={r.isActive ? 'success' : 'secondary'} /> }
    ],
    fields: [
      { name: 'branchCode', label: 'Mã chi nhánh', required: true, defaultValue: '' },
      { name: 'branchName', label: 'Tên Showroom', required: true, defaultValue: '' },
      { name: 'region', label: 'Khu vực', type: 'select', options: ['Miền Bắc', 'Miền Trung', 'Miền Nam'], defaultValue: 'Miền Bắc' },
      { name: 'provinceCode', label: 'Mã Tỉnh', required: true, defaultValue: 'HN' },
      { name: 'address', label: 'Địa chỉ', defaultValue: '' },
      { name: 'phone', label: 'Điện thoại', defaultValue: '' },
      { name: 'managerName', label: 'Giám đốc chi nhánh', defaultValue: '' },
      { name: 'bayCount', label: 'Số khoang PDI/giao xe', type: 'number', defaultValue: 12 },
      { name: 'isActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  vehicles: {
    title: 'Kho Xe Thực tế theo Số khung (VIN Stock)',
    subtitle: 'Quản lý tồn kho xe vật lý theo số VIN, vị trí bãi, tuổi tồn kho, trạng thái giữ chỗ & PDI.',
    columns: [
      { key: 'vin', title: 'Số khung VIN', render: r => <><strong>{r.vin}</strong><div className="muted" style={{ fontSize: 11.5 }}>Máy: {r.engineNo || '—'} · Khung: {r.chassisNo || '—'}</div></> },
      { key: 'model', title: 'Dòng xe / Màu', render: r => <><strong>{r.modelName}</strong><div className="muted" style={{ fontSize: 11.5 }}>{r.modelCode} · {r.exteriorColor}</div></> },
      { key: 'branch', title: 'Chi nhánh / Bãi', render: r => <>{r.branchCode}<div className="muted" style={{ fontSize: 11.5 }}>{r.warehouseZone}</div></> },
      { key: 'arrivalDate', title: 'Ngày nhập bãi', render: r => fmtDate(r.arrivalDate) },
      { key: 'status', title: 'Trạng thái Kho', render: r => <Badge text={r.status} css={r.status === 'InStock' ? 'success' : r.status === 'Allocated' ? 'warning' : r.status === 'Delivered' ? 'primary' : 'info'} /> },
      { key: 'pdiStatus', title: 'PDI', render: r => <Badge text={r.pdiStatus} css={r.pdiStatus === 'Passed' ? 'success' : 'warning'} /> },
      { key: 'reserved', title: 'Deal đang giữ', render: r => r.reservedDealCode || '—' },
      { key: 'costPrice', title: 'Giá vốn', align: 'right', render: r => fmtMoney(r.costPrice) }
    ],
    fields: [
      { name: 'vin', label: 'Số khung VIN (17 ký tự)', required: true, defaultValue: '' },
      { name: 'engineNo', label: 'Số máy', defaultValue: '' },
      { name: 'chassisNo', label: 'Số khung phụ', defaultValue: '' },
      { name: 'modelCode', label: 'Mã Model (TUC, ACC, SANTA...)', required: true, defaultValue: 'TUC' },
      { name: 'modelName', label: 'Tên dòng xe', required: true, defaultValue: 'Hyundai Tucson' },
      { name: 'branchCode', label: 'Chi nhánh', required: true, defaultValue: 'SR-HN-01' },
      { name: 'warehouseZone', label: 'Khu vực bãi', defaultValue: 'Bãi A1' },
      { name: 'exteriorColor', label: 'Màu ngoại thất', defaultValue: 'Trắng' },
      { name: 'status', label: 'Trạng thái', type: 'select', options: ['InTransit', 'InStock', 'Reserved', 'Allocated', 'InPDI', 'ReadyForDelivery', 'Delivered', 'Damaged'], defaultValue: 'InStock' },
      { name: 'pdiStatus', label: 'Tình trạng PDI', type: 'select', options: ['Passed', 'InProgress', 'Pending', 'Failed'], defaultValue: 'Passed' },
      { name: 'costPrice', label: 'Giá vốn (đ)', type: 'number', defaultValue: 795000000 }
    ]
  },
  consultants: {
    title: 'Đội ngũ Tư vấn Bán hàng (Sales Consultants)',
    subtitle: 'Thiết lập chỉ tiêu tháng, nhóm bán hàng, hạn mức chiết khấu TVBH & bậc hoa hồng.',
    columns: [
      { key: 'staffCode', title: 'Mã NV', render: r => <strong>{r.staffCode}</strong> },
      { key: 'fullName', title: 'Họ tên TVBH', render: r => <><strong>{r.fullName}</strong><div className="muted" style={{ fontSize: 11.5 }}>{r.phone} · {r.email || ''}</div></> },
      { key: 'branch', title: 'Chi nhánh / Nhóm', render: r => <>{r.branchCode}<div className="muted" style={{ fontSize: 11.5 }}>{r.teamName}</div></> },
      { key: 'monthlyTargetUnits', title: 'Chỉ tiêu (xe/tháng)', align: 'right', render: r => r.monthlyTargetUnits },
      { key: 'maxDiscountLimitPct', title: 'Max CK TVBH', align: 'right', render: r => `${r.maxDiscountLimitPct}%` },
      { key: 'tier', title: 'Bậc HH', render: r => <Badge text={r.commissionTier} css="primary" /> },
      { key: 'isActive', title: 'Trạng thái', render: r => <Badge text={r.isActive ? 'Đang làm' : 'Nghỉ'} css={r.isActive ? 'success' : 'secondary'} /> }
    ],
    fields: [
      { name: 'staffCode', label: 'Mã nhân viên', required: true, defaultValue: '' },
      { name: 'fullName', label: 'Họ tên', required: true, defaultValue: '' },
      { name: 'phone', label: 'Số ĐT', required: true, defaultValue: '' },
      { name: 'email', label: 'Email', defaultValue: '' },
      { name: 'branchCode', label: 'Chi nhánh', defaultValue: 'SR-HN-01' },
      { name: 'teamName', label: 'Nhóm sản phẩm', defaultValue: 'Nhóm C/D-SUV' },
      { name: 'monthlyTargetUnits', label: 'Chỉ tiêu xe/tháng', type: 'number', defaultValue: 5 },
      { name: 'maxDiscountLimitPct', label: 'Max CK tự quyết (%)', type: 'number', defaultValue: 5 },
      { name: 'commissionTier', label: 'Hạng hoa hồng', type: 'select', options: ['Junior', 'Standard', 'Senior', 'Lead'], defaultValue: 'Senior' },
      { name: 'isActive', label: 'Đang làm việc', type: 'checkbox', defaultValue: true }
    ]
  },
  'demo-vehicles': {
    title: 'Đội xe Lái thử (Demo Vehicles Fleet)',
    subtitle: 'Quản lý xe demo gắn biển kiểm soát, ODO hiện tại, hạn bảo hiểm và tình trạng điều xe lái thử.',
    columns: [
      { key: 'vehicleCode', title: 'Mã xe Demo', render: r => <strong>{r.vehicleCode}</strong> },
      { key: 'plateNo', title: 'Biển kiểm soát', render: r => <span className="pill">{r.plateNo}</span> },
      { key: 'modelName', title: 'Dòng xe', render: r => r.modelName },
      { key: 'branchCode', title: 'Chi nhánh', render: r => r.branchCode },
      { key: 'currentOdo', title: 'ODO (km)', align: 'right', render: r => (r.currentOdo || 0).toLocaleString('vi-VN') },
      { key: 'insuranceExpiry', title: 'Hạn BH TNDS', render: r => fmtDate(r.insuranceExpiry) },
      { key: 'status', title: 'Trạng thái', render: r => <Badge text={r.status} css={r.status === 'Available' ? 'success' : r.status === 'Maintenance' ? 'danger' : 'warning'} /> }
    ],
    fields: [
      { name: 'vehicleCode', label: 'Mã xe Demo', required: true, defaultValue: '' },
      { name: 'plateNo', label: 'Biển số', required: true, defaultValue: '' },
      { name: 'modelName', label: 'Tên dòng xe', required: true, defaultValue: 'Hyundai Tucson' },
      { name: 'branchCode', label: 'Chi nhánh', defaultValue: 'SR-HN-01' },
      { name: 'currentOdo', label: 'Số km ODO', type: 'number', defaultValue: 1500 },
      { name: 'status', label: 'Trạng thái', type: 'select', options: ['Available', 'Booked', 'InDrive', 'Maintenance'], defaultValue: 'Available' },
      { name: 'note', label: 'Ghi chú', defaultValue: '' }
    ]
  },
  customers: {
    title: 'Hồ sơ Khách hàng Master (Customer 360°)',
    subtitle: 'Quản lý danh bạ khách hàng Cá nhân/Doanh nghiệp, CCCD/MST xuất HĐĐT TT78 và điểm thành viên Loyalty.',
    columns: [
      { key: 'customerCode', title: 'Mã KH', render: r => <strong>{r.customerCode}</strong> },
      { key: 'customerType', title: 'Loại', render: r => <Badge text={r.customerType} css={r.customerType === 'Doanh nghiệp' ? 'primary' : 'info'} /> },
      { key: 'fullName', title: 'Họ tên / Công ty', render: r => <><strong>{r.fullName}</strong><div className="muted" style={{ fontSize: 11.5 }}>{r.phone} · {r.address || ''}</div></> },
      { key: 'idOrTax', title: 'CCCD / MST', render: r => r.taxCode || r.identityNo || '—' },
      { key: 'provinceCode', title: 'Tỉnh ĐK', render: r => r.provinceCode },
      { key: 'loyaltyTier', title: 'Hạng thẻ', render: r => <Badge text={r.loyaltyTier} css="warning" /> },
      { key: 'pointsBalance', title: 'Điểm Loyalty', align: 'right', render: r => (r.pointsBalance || 0).toLocaleString('vi-VN') }
    ],
    fields: [
      { name: 'customerCode', label: 'Mã khách hàng', required: true, defaultValue: '' },
      { name: 'customerType', label: 'Phân loại', type: 'select', options: ['Cá nhân', 'Doanh nghiệp'], defaultValue: 'Cá nhân' },
      { name: 'fullName', label: 'Họ tên / Doanh nghiệp', required: true, defaultValue: '' },
      { name: 'phone', label: 'Số ĐT', required: true, defaultValue: '' },
      { name: 'email', label: 'Email', defaultValue: '' },
      { name: 'identityNo', label: 'CCCD', defaultValue: '' },
      { name: 'taxCode', label: 'Mã số thuế', defaultValue: '' },
      { name: 'provinceCode', label: 'Tỉnh/TP', defaultValue: 'HN' },
      { name: 'address', label: 'Địa chỉ', defaultValue: '' },
      { name: 'loyaltyTier', label: 'Hạng thẻ', type: 'select', options: ['Bạc', 'Vàng', 'Kim cương'], defaultValue: 'Bạc' },
      { name: 'pointsBalance', label: 'Điểm thưởng', type: 'number', defaultValue: 0 }
    ]
  },
  'tax-rules': {
    title: 'Biểu thuế Trước bạ & Phí Biển số VN 2026',
    subtitle: 'Tham số hóa mức thu LPTB theo tỉnh thành, miễn 0% LPTB xe điện BEV (NĐ 51/2025) & phí biển số TT 60/2023.',
    columns: [
      { key: 'provinceCode', title: 'Mã Tỉnh', render: r => <strong>{r.provinceCode}</strong> },
      { key: 'provinceName', title: 'Tỉnh / Thành phố', render: r => r.provinceName },
      { key: 'feeZone', title: 'Khu vực biển', render: r => <span className="pill">{r.feeZone}</span> },
      { key: 'passengerLptbPct', title: 'LPTB Xe con', align: 'right', render: r => `${r.passengerLptbPct}%` },
      { key: 'pickupLptbPct', title: 'LPTB Bán tải', align: 'right', render: r => `${r.pickupLptbPct}%` },
      { key: 'evLptbPct', title: 'LPTB Xe điện', align: 'right', render: r => <Badge text={`${r.evLptbPct}%`} css="success" /> },
      { key: 'plateFeeVnd', title: 'Phí cấp biển', align: 'right', render: r => fmtMoney(r.plateFeeVnd) }
    ],
    fields: [
      { name: 'provinceCode', label: 'Mã Tỉnh', required: true, defaultValue: '' },
      { name: 'provinceName', label: 'Tên Tỉnh/TP', required: true, defaultValue: '' },
      { name: 'feeZone', label: 'Khu vực', type: 'select', options: ['Khu vực I', 'Khu vực II', 'Khu vực III'], defaultValue: 'Khu vực II' },
      { name: 'passengerLptbPct', label: 'LPTB Xe con (%)', type: 'number', defaultValue: 10 },
      { name: 'pickupLptbPct', label: 'LPTB Bán tải (%)', type: 'number', defaultValue: 6 },
      { name: 'evLptbPct', label: 'LPTB Xe điện BEV (%)', type: 'number', defaultValue: 0 },
      { name: 'plateFeeVnd', label: 'Phí biển số (VNĐ)', type: 'number', defaultValue: 1000000 },
      { name: 'legalNote', label: 'Căn cứ pháp lý', defaultValue: 'TT 60/2023 & NĐ 51/2025' }
    ]
  },
  accessories: {
    title: 'Danh mục Gói Phụ kiện & Dịch vụ (Accessories)',
    subtitle: 'Quản lý gói phim cách nhiệt, phủ Ceramic, sạc tại nhà Wallbox và biên lãi phụ kiện.',
    columns: [
      { key: 'packageCode', title: 'Mã Gói', render: r => <strong>{r.packageCode}</strong> },
      { key: 'packageName', title: 'Tên Gói phụ kiện', render: r => r.packageName },
      { key: 'category', title: 'Phân loại', render: r => <span className="pill">{r.category}</span> },
      { key: 'costPrice', title: 'Giá vốn', align: 'right', render: r => fmtMoney(r.costPrice) },
      { key: 'retailPrice', title: 'Giá bán lẻ', align: 'right', render: r => <strong>{fmtMoney(r.retailPrice)}</strong> },
      { key: 'applicableModels', title: 'Áp dụng xe', render: r => r.applicableModels || 'ALL' },
      { key: 'isActive', title: 'Trạng thái', render: r => <Badge text={r.isActive ? 'Đang bán' : 'Ngừng'} css={r.isActive ? 'success' : 'secondary'} /> }
    ],
    fields: [
      { name: 'packageCode', label: 'Mã Gói', required: true, defaultValue: '' },
      { name: 'packageName', label: 'Tên Gói', required: true, defaultValue: '' },
      { name: 'category', label: 'Danh mục', defaultValue: 'Combo 3S' },
      { name: 'costPrice', label: 'Giá vốn (đ)', type: 'number', defaultValue: 5000000 },
      { name: 'retailPrice', label: 'Giá bán lẻ (đ)', type: 'number', defaultValue: 10000000 },
      { name: 'applicableModels', label: 'Model áp dụng (ALL hoặc mã)', defaultValue: 'ALL' },
      { name: 'isActive', label: 'Đang kinh doanh', type: 'checkbox', defaultValue: true }
    ]
  },
  promotions: {
    title: 'Chương trình Khuyến mãi & Ngân sách (Promotions)',
    subtitle: 'Kiểm soát mã ưu đãi, phạm vi dòng xe áp dụng và hạn mức ngân sách đã giải ngân.',
    columns: [
      { key: 'promoCode', title: 'Mã CTKM', render: r => <strong>{r.promoCode}</strong> },
      { key: 'promoName', title: 'Tên Chương trình', render: r => <><strong>{r.promoName}</strong><div className="muted" style={{ fontSize: 11.5 }}>Áp dụng: {r.applicableModelCodes}</div></> },
      { key: 'discountType', title: 'Hình thức', render: r => <Badge text={r.discountType} css="primary" /> },
      { key: 'discountValue', title: 'Giá trị ưu đãi', align: 'right', render: r => r.discountType === 'Percent' ? `${r.discountValue}%` : fmtMoney(r.discountValue) },
      { key: 'budget', title: 'Ngân sách / Đã dùng', align: 'right', render: r => <>{fmtMoney(r.totalBudget)}<div className="muted" style={{ fontSize: 11.5 }}>Đã dùng: {fmtMoney(r.redeemedAmount)}</div></> },
      { key: 'validTo', title: 'Hết hạn', render: r => fmtDate(r.validTo) },
      { key: 'isActive', title: 'Trạng thái', render: r => <Badge text={r.isActive ? 'Hiệu lực' : 'Đóng'} css={r.isActive ? 'success' : 'secondary'} /> }
    ],
    fields: [
      { name: 'promoCode', label: 'Mã CTKM', required: true, defaultValue: '' },
      { name: 'promoName', label: 'Tên chương trình', required: true, defaultValue: '' },
      { name: 'discountType', label: 'Loại ưu đãi', type: 'select', options: ['Amount', 'Percent', 'AccessoryGift'], defaultValue: 'Amount' },
      { name: 'discountValue', label: 'Mức ưu đãi', type: 'number', defaultValue: 15000000 },
      { name: 'applicableModelCodes', label: 'Dòng xe áp dụng', defaultValue: 'ALL' },
      { name: 'totalBudget', label: 'Tổng ngân sách (đ)', type: 'number', defaultValue: 500000000 },
      { name: 'isActive', label: 'Đang chạy', type: 'checkbox', defaultValue: true }
    ]
  },
  banks: {
    title: 'Ngân hàng Đối tác & Hạn mức Tín dụng (Bank Partners)',
    subtitle: 'Quản lý lãi suất ưu đãi liên kết, tỷ lệ LTV tối đa, SLA phê duyệt và cán bộ tín dụng RM.',
    columns: [
      { key: 'bankCode', title: 'Mã NH', render: r => <strong>{r.bankCode}</strong> },
      { key: 'bankName', title: 'Ngân hàng', render: r => r.bankName },
      { key: 'preferentialRatePct', title: 'Lãi suất ưu đãi', align: 'right', render: r => `${r.preferentialRatePct}%/năm` },
      { key: 'maxLtvPct', title: 'Max LTV / Kỳ hạn', align: 'right', render: r => `${r.maxLtvPct}% · ${r.maxTermMonths}T` },
      { key: 'slaApprovalHours', title: 'SLA duyệt', align: 'right', render: r => `${r.slaApprovalHours} giờ` },
      { key: 'rm', title: 'RM Liên hệ', render: r => <>{r.rmContactName || '—'}<div className="muted" style={{ fontSize: 11.5 }}>{r.rmPhone || ''}</div></> },
      { key: 'isActive', title: 'Trạng thái', render: r => <Badge text={r.isActive ? 'Liên kết' : 'Tạm ngưng'} css={r.isActive ? 'success' : 'secondary'} /> }
    ],
    fields: [
      { name: 'bankCode', label: 'Mã Ngân hàng', required: true, defaultValue: '' },
      { name: 'bankName', label: 'Tên Ngân hàng', required: true, defaultValue: '' },
      { name: 'preferentialRatePct', label: 'Lãi suất ưu đãi (%/năm)', type: 'number', defaultValue: 7.9 },
      { name: 'maxLtvPct', label: 'Tỷ lệ vay tối đa (%)', type: 'number', defaultValue: 85 },
      { name: 'maxTermMonths', label: 'Kỳ hạn tối đa (tháng)', type: 'number', defaultValue: 96 },
      { name: 'slaApprovalHours', label: 'SLA phê duyệt (giờ)', type: 'number', defaultValue: 24 },
      { name: 'rmContactName', label: 'Cán bộ RM', defaultValue: '' },
      { name: 'rmPhone', label: 'SĐT RM', defaultValue: '' },
      { name: 'isActive', label: 'Đang liên kết', type: 'checkbox', defaultValue: true }
    ]
  },
  'reason-codes': {
    title: 'Bộ Mã Lý do Mất khách / Hủy Deal (Pareto Reason Codes)',
    subtitle: 'Chuẩn hóa nguyên nhân đóng Lead Lost, hủy Thương vụ và chậm giao xe để phân tích Pareto BI.',
    columns: [
      { key: 'category', title: 'Nhóm quy trình', render: r => <Badge text={r.category} css={r.category === 'LeadLost' ? 'danger' : r.category === 'DealCancel' ? 'warning' : 'info'} /> },
      { key: 'code', title: 'Mã Lý do', render: r => <strong>{r.code}</strong> },
      { key: 'title', title: 'Tiêu đề ngắn', render: r => r.title },
      { key: 'description', title: 'Mô tả chi tiết', render: r => <span className="muted">{r.description || '—'}</span> },
      { key: 'isActive', title: 'Trạng thái', render: r => <Badge text={r.isActive ? 'Áp dụng' : 'Khóa'} css={r.isActive ? 'success' : 'secondary'} /> }
    ],
    fields: [
      { name: 'category', label: 'Phân loại', type: 'select', options: ['LeadLost', 'DealCancel', 'Delay'], defaultValue: 'LeadLost' },
      { name: 'code', label: 'Mã lý do', required: true, defaultValue: '' },
      { name: 'title', label: 'Tiêu đề', required: true, defaultValue: '' },
      { name: 'description', label: 'Mô tả', defaultValue: '' },
      { name: 'isActive', label: 'Đang áp dụng', type: 'checkbox', defaultValue: true }
    ]
  },
  'trade-ins': {
    title: 'Thẩm định Thu đổi Xe cũ (Trade-in Appraisals)',
    subtitle: 'Định giá xe cũ khách hàng đổi mua xe mới, xếp hạng chất lượng và đối trừ giá trị hợp đồng.',
    columns: [
      { key: 'appraisalNo', title: 'Số Phiếu', render: r => <strong>{r.appraisalNo}</strong> },
      { key: 'customer', title: 'Khách hàng', render: r => <><strong>{r.customerName}</strong><div className="muted" style={{ fontSize: 11.5 }}>{r.customerPhone}</div></> },
      { key: 'car', title: 'Xe cũ / Biển số', render: r => <><strong>{r.brandModel}</strong><div className="muted" style={{ fontSize: 11.5 }}>SX {r.manufactureYear} · {r.plateNo}</div></> },
      { key: 'odoKm', title: 'ODO / Hạng', align: 'right', render: r => `${(r.odoKm || 0).toLocaleString('vi-VN')} km · ${r.conditionGrade}` },
      { key: 'approvedPrice', title: 'Giá duyệt thu mua', align: 'right', render: r => <strong style={{ color: 'var(--brand)' }}>{fmtMoney(r.approvedPrice)}</strong> },
      { key: 'status', title: 'Trạng thái', render: r => <Badge text={r.status} css={r.status === 'Accepted' || r.status === 'AppliedToDeal' ? 'success' : r.status === 'Rejected' ? 'danger' : 'warning'} /> }
    ],
    fields: [
      { name: 'customerName', label: 'Tên khách hàng', required: true, defaultValue: '' },
      { name: 'customerPhone', label: 'SĐT', required: true, defaultValue: '' },
      { name: 'brandModel', label: 'Hãng & Dòng xe cũ', required: true, defaultValue: '' },
      { name: 'manufactureYear', label: 'Năm SX', type: 'number', defaultValue: 2021 },
      { name: 'plateNo', label: 'Biển số', defaultValue: '' },
      { name: 'odoKm', label: 'Số ODO (km)', type: 'number', defaultValue: 45000 },
      { name: 'conditionGrade', label: 'Xếp hạng', type: 'select', options: ['A+', 'A', 'B+', 'B', 'C'], defaultValue: 'A' },
      { name: 'offeredPrice', label: 'Giá đề xuất (đ)', type: 'number', defaultValue: 450000000 },
      { name: 'approvedPrice', label: 'Giá duyệt thu mua (đ)', type: 'number', defaultValue: 450000000 },
      { name: 'status', label: 'Trạng thái', type: 'select', options: ['Requested', 'Inspected', 'Offered', 'Accepted', 'AppliedToDeal', 'Rejected'], defaultValue: 'Offered' },
      { name: 'appraiserName', label: 'KTV Thẩm định', defaultValue: 'KTV Xe cũ Tuấn' },
      { name: 'note', label: 'Ghi chú', defaultValue: '' }
    ]
  }
}

export default function MasterDataPage({ resource, orgVersion, notify }) {
  const cfg = CONFIGS[resource] || CONFIGS.branches
  const [rows, setRows] = useState([])
  const [total, setTotal] = useState(0)
  const [totalPages, setTotalPages] = useState(1)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)
  const [q, setQ] = useState('')
  const [err, setErr] = useState('')
  const [modalRow, setModalRow] = useState(null)
  const [deleteTarget, setDeleteTarget] = useState(null)

  const load = async (pg = page, sz = pageSize) => {
    setErr('')
    try {
      const r = await api.mastersList(resource, { q, page: pg, pageSize: sz })
      setRows(r.data.items || [])
      setTotal(r.data.total ?? 0)
      setTotalPages(r.data.totalPages ?? 1)
      setPage(r.data.page ?? pg)
    } catch (e) { setErr(e.message) }
  }

  useEffect(() => { setPage(1); setQ(''); load(1, pageSize) }, [resource, orgVersion])
  useEffect(() => { load(page, pageSize) }, [page, pageSize])

  useVinaPageExport(() => ({
    title: cfg.title,
    onExportExcel: () => api.exportMasterExcel(resource, q),
    onExportPdf: () => api.exportMasterPdf(resource, q)
  }), [resource, q, cfg.title])

  const hasMediaThumb = ['vehicles', 'demo-vehicles', 'accessories', 'trade-ins'].includes(resource)
  const getRowMediaKey = (r) => `${resource}:${r.id || r.vin || r.vehicleCode || r.packageCode || r.appraisalNo || ''}`
  const getRowMediaKind = () => (resource === 'accessories' ? 'accessory' : 'vehicle')

  const handleSave = async (payload, mediaBundle) => {
    try {
      if (modalRow?.id) {
        await api.mastersUpdate(resource, modalRow.id, payload)
        if (mediaBundle) saveShowroomMediaBundle(getRowMediaKey(modalRow), mediaBundle)
        notify(true, 'Đã cập nhật bản ghi danh mục.')
      } else {
        await api.mastersCreate(resource, payload)
        if (mediaBundle) saveShowroomMediaBundle(`${resource}:${payload.vin || payload.vehicleCode || payload.packageCode || payload.plateNo || 'new'}`, mediaBundle)
        notify(true, 'Đã thêm bản ghi danh mục mới.')
      }
      setModalRow(null)
      load(1, pageSize)
    } catch (e) { notify(false, e.message) }
  }

  const handleDelete = async () => {
    if (!deleteTarget) return
    try {
      await api.mastersDelete(resource, deleteTarget.id)
      notify(true, 'Đã xóa bản ghi.')
      setDeleteTarget(null)
      load(page, pageSize)
    } catch (e) { notify(false, e.message); setDeleteTarget(null) }
  }

  return (
    <section className="showroom-master-presentation" data-resource={resource}>
      <div className="toolbar">
        <div>
          <h1 style={{ margin: 0 }}>{cfg.title}</h1>
          <div className="muted" style={{ fontSize: 12.5 }}>{cfg.subtitle}</div>
        </div>
        <div className="sp" />
        <input style={{ maxWidth: 210 }} aria-label="Tìm nhanh danh mục" placeholder="Tìm nhanh danh mục…" value={q}
          onChange={e => setQ(e.target.value)} onKeyDown={e => e.key === 'Enter' && load(1, pageSize)} />
        <button className="btn ghost sm" onClick={() => load(1, pageSize)}>Tìm</button>
        <button className="btn sm" onClick={() => setModalRow({})}>+ Thêm mới</button>
      </div>

      {err && <Flash msg={{ ok: false, text: err }} />}

      <div className="table-wrap">
        <table role="table">
          <thead role="rowgroup">
            <tr role="row">
              {hasMediaThumb && <th role="columnheader" style={{ width: 60 }}>Ảnh</th>}
              {cfg.columns.map(c => (
                <th role="columnheader" key={c.key} className={c.align === 'right' ? 'right' : ''}>{c.title}</th>
              ))}
              <th role="columnheader" className="right">Thao tác</th>
            </tr>
          </thead>
          <tbody role="rowgroup">
            {rows.map(r => {
              const savedMedia = hasMediaThumb ? loadShowroomMediaBundle(getRowMediaKey(r)) : null
              const thumbSrc = hasMediaThumb ? resolveShowroomThumb(r.imageUrl || savedMedia?.images || '', {
                title: r.modelName || r.packageName || r.brandModel || cfg.title,
                code: r.vin || r.vehicleCode || r.packageCode || r.appraisalNo || '',
                subtitle: r.exteriorColor || r.plateNo || r.category || '',
                kind: getRowMediaKind()
              }) : ''
              return (
              <tr key={r.id} role="row">
                {hasMediaThumb && (
                  <td role="cell" data-label="Ảnh">
                    <img
                      src={thumbSrc}
                      alt={r.modelName || r.packageName || r.vin || cfg.title}
                      style={{ width: 48, height: 34, objectFit: 'cover', borderRadius: 6, border: '1px solid var(--border)', display: 'block', background: '#f8fafc' }}
                      onError={(e) => { e.currentTarget.onerror = null; e.currentTarget.src = buildShowroomSvgDataUrl({ title: r.modelName || cfg.title, code: r.vin || '', kind: getRowMediaKind() }) }}
                    />
                  </td>
                )}
                {cfg.columns.map(c => (
                  <td role="cell" data-label={c.title} key={c.key} className={c.align === 'right' ? 'right' : ''}>{c.render(r)}</td>
                ))}
                <td role="cell" data-label="Thao tác" className="right">
                  <div className="actions">
                    <button className="btn gray xs" onClick={() => setModalRow(r)}>Sửa</button>
                    <button className="btn danger xs" onClick={() => setDeleteTarget(r)}>Xóa</button>
                  </div>
                </td>
              </tr>
            )})}
            {rows.length === 0 && (
              <tr role="row" className="showroom-master-empty"><td role="cell" colSpan={cfg.columns.length + (hasMediaThumb ? 2 : 1)} className="muted" style={{ padding: 20 }}>Chưa có dữ liệu phù hợp.</td></tr>
            )}
          </tbody>
        </table>
      </div>

      <Pagination page={page} pageSize={pageSize} total={total} totalPages={totalPages}
        onPageChange={p => setPage(p)} onPageSizeChange={sz => { setPage(1); setPageSize(sz) }} />

      {modalRow !== null && (
        <MasterUpsertModal cfg={cfg} resource={resource} initial={modalRow} onClose={() => setModalRow(null)} onSave={handleSave} />
      )}

      {deleteTarget && (
        <ConfirmModal title="Xác nhận xóa danh mục"
          message="Bạn có chắc chắn muốn xóa bản ghi danh mục này khỏi cơ sở dữ liệu?"
          onCancel={() => setDeleteTarget(null)} onConfirm={handleDelete} />
      )}
    </section>
  )
}

function MasterUpsertModal({ cfg, resource, initial, onClose, onSave }) {
  const isEdit = Boolean(initial?.id)
  const [form, setForm] = useState(() => {
    const obj = {}
    cfg.fields.forEach(f => { obj[f.name] = initial?.[f.name] ?? f.defaultValue })
    return obj
  })
  const mediaScope = `${resource}:${initial?.id || initial?.vin || initial?.vehicleCode || initial?.packageCode || initial?.appraisalNo || 'new'}`
  const [mediaBundle, setMediaBundle] = useState(() => loadShowroomMediaBundle(mediaScope))

  const submit = (e) => {
    e.preventDefault()
    const payload = { ...form }
    cfg.fields.forEach(f => {
      if (f.type === 'number') payload[f.name] = Number(payload[f.name]) || 0
      if (f.type === 'checkbox') payload[f.name] = Boolean(payload[f.name])
    })
    onSave(payload, mediaBundle)
  }

  return (
    <Modal title={isEdit ? `Chỉnh sửa — ${cfg.title}` : `Thêm mới — ${cfg.title}`} wide onClose={onClose}>
      <form onSubmit={submit}>
        <div className="grid-2">
          {cfg.fields.map(f => (
            <Field key={f.name} label={`${f.label}${f.required ? ' *' : ''}`}>
              {f.type === 'select' ? (
                <select value={form[f.name] ?? ''} onChange={e => setForm({ ...form, [f.name]: e.target.value })}>
                  {(f.options || []).map(opt => <option key={opt} value={opt}>{opt}</option>)}
                </select>
              ) : f.type === 'checkbox' ? (
                <label style={{ display: 'flex', alignItems: 'center', gap: 8, marginTop: 6 }}>
                  <input type="checkbox" checked={Boolean(form[f.name])} onChange={e => setForm({ ...form, [f.name]: e.target.checked })} />
                  <span>Kích hoạt</span>
                </label>
              ) : (
                <input type={f.type === 'number' ? 'number' : 'text'} step={f.type === 'number' ? 'any' : undefined}
                  required={f.required} value={form[f.name] ?? ''} onChange={e => setForm({ ...form, [f.name]: e.target.value })} />
              )}
            </Field>
          ))}
        </div>
        {['vehicles', 'demo-vehicles', 'accessories', 'trade-ins'].includes(resource) && (
          <InlineShowroomMediaBlock
            title={form.modelName || form.packageName || form.brandModel || cfg.title}
            heading="Ảnh xe / Video kiểm tra PDI / Hồ sơ PDF"
            fallbackMeta={{ title: form.modelName || form.packageName || cfg.title, code: form.vin || form.vehicleCode || form.packageCode || '', kind: resource === 'accessories' ? 'accessory' : 'vehicle' }}
            bundle={mediaBundle}
            onChange={setMediaBundle}
          />
        )}
        <div className="actions" style={{ marginTop: 14 }}>
          <button type="button" className="btn gray sm" onClick={onClose}>Hủy</button>
          <button type="submit" className="btn sm">{isEdit ? 'Lưu thay đổi' : 'Lưu bản ghi'}</button>
        </div>
      </form>
    </Modal>
  )
}
