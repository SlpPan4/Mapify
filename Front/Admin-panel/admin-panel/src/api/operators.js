import { get, post, put, del } from './client.js'

export function getOperators() {
  return get('api/operators')
}

export function createOperator(data) {
  return post('api/operators', data)
}

export function updateOperator(id, data) {
  return put(`api/operators/${id}`, data)
}

export function deleteOperator(id) {
  return del(`api/operators/${id}`)
}

export function assignOperatorToStrat(operatorId, stratId) {
  return post(`api/operators/${operatorId}/assign/${stratId}`)
}

export function removeOperatorFromStrat(operatorId, stratId) {
  return del(`api/operators/${operatorId}/remove/${stratId}`)
}
