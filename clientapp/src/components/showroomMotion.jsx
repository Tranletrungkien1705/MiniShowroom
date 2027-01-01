import React from 'react'
import { SuitePendingStage } from './suiteMotion.jsx'
import './showroomMotion.css'

export function ShowroomPending(props) {
  return <SuitePendingStage brand="MiniShowroom" {...props} className="sr-pending" />
}
