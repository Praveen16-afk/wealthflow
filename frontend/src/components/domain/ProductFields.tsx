import { useState } from 'react'
import type { ProductDetails } from '../../api/applicationApi'

export function readProductFields(code: string, form: HTMLFormElement): ProductDetails {
  const data = new FormData(form)
  const text = (key: string) => String(data.get(key) ?? '').trim() || undefined
  const number = (key: string) => text(key) === undefined ? undefined : Number(text(key))
  const yes = (key: string) => text(key) === undefined ? undefined : text(key) === 'Yes'
  const nominee = { nomineeName: text('nomineeName'), nomineeRelationship: text('nomineeRelationship') }
  switch (code) {
    case 'SAV-001':
      return { savingsAccount: { accountType: text('accountType'), initialDeposit: number('initialDeposit'),
        debitCardRequired: yes('debitCardRequired'), chequeBookRequired: yes('chequeBookRequired'), ...nominee } }
    case 'PLOAN-001':
      return { personalLoan: { loanAmount: number('loanAmount'), loanPurpose: text('loanPurpose'),
        tenureMonths: number('tenureMonths'), existingMonthlyEMI: number('existingMonthlyEMI'),
        employmentDurationMonths: number('employmentDurationMonths'), employerOrBusinessName: text('employerOrBusinessName') } }
    case 'CC-001':
      return { creditCard: { cardType: text('cardType'), requestedCreditLimit: number('requestedCreditLimit'),
        existingCreditCard: yes('existingCreditCard'), existingCreditLimit: number('existingCreditLimit'),
        existingMonthlyEMI: number('existingMonthlyEMI') } }
    case 'FD-001':
      return { fixedDeposit: { depositAmount: number('depositAmount'), tenureMonths: number('tenureMonths'),
        interestPayoutFrequency: text('interestPayoutFrequency'), maturityInstruction: text('maturityInstruction'), ...nominee } }
    default: throw new Error('This product is unavailable.')
  }
}

function choice(label: string, name: string, options: (string | number)[], value?: string | number | boolean,
  change?: (value: string) => void) {
  const selected = typeof value === 'boolean' ? (value ? 'Yes' : 'No') : value
  return <label>{label}
    <select name={name} defaultValue={selected ?? ''} onChange={e => change?.(e.target.value)}>
      <option value="">Select…</option>
      {options.map(option => <option key={option} value={option}>{option}</option>)}
    </select>
  </label>
}

function amount(label: string, name: string, value?: number) {
  return <label>{label} (₹)<input type="number" step="0.01" min="0" name={name} defaultValue={value ?? ''} /></label>
}

export function ProductFields({ code, details, employment, readOnly = false }: {
  code: string; details?: ProductDetails | null; employment?: string | null; readOnly?: boolean
}) {
  const savings = details?.savingsAccount
  const loan = details?.personalLoan
  const card = details?.creditCard
  const deposit = details?.fixedDeposit
  const nominee = savings ?? deposit
  const [hasNominee, setHasNominee] = useState(!!nominee?.nomineeName)
  const [hasCard, setHasCard] = useState(card?.existingCreditCard === true)
  const [payout, setPayout] = useState(deposit?.interestPayoutFrequency)
  const working = employment === 'Salaried' || employment === 'Self-employed'
  const maturity = ['Credit to Account', 'Renew Principal']
  if (!payout || payout === 'At Maturity') maturity.push('Renew Principal and Interest')

  return <fieldset disabled={readOnly} className="form-grid sm:grid-cols-2">
    {code === 'SAV-001' && <>
      {choice('Account type', 'accountType', ['Regular Savings', 'Zero Balance Savings'], savings?.accountType)}
      {amount('Initial deposit', 'initialDeposit', savings?.initialDeposit)}
      {choice('Debit card required', 'debitCardRequired', ['Yes', 'No'], savings?.debitCardRequired)}
      {choice('Cheque book required (optional)', 'chequeBookRequired', ['Yes', 'No'], savings?.chequeBookRequired)}
    </>}
    {code === 'PLOAN-001' && <>
      {amount('Loan amount', 'loanAmount', loan?.loanAmount)}
      {choice('Loan purpose', 'loanPurpose', ['Education', 'Medical', 'Home Renovation', 'Travel', 'Personal Expenses', 'Other'], loan?.loanPurpose)}
      {choice('Tenure (months)', 'tenureMonths', [12, 24, 36, 48, 60], loan?.tenureMonths)}
      {amount('Existing monthly EMI', 'existingMonthlyEMI', loan?.existingMonthlyEMI)}
      {working && <>
        <label>Employment duration (months)<input name="employmentDurationMonths" type="number" min="0"
          defaultValue={loan?.employmentDurationMonths ?? ''} /></label>
        <label>Employer or business name<input name="employerOrBusinessName" maxLength={150}
          defaultValue={loan?.employerOrBusinessName ?? ''} /></label>
      </>}
    </>}
    {code === 'CC-001' && <>
      {choice('Card type', 'cardType', ['Classic', 'Gold', 'Platinum'], card?.cardType)}
      {amount('Requested credit limit', 'requestedCreditLimit', card?.requestedCreditLimit)}
      {choice('Already have a credit card?', 'existingCreditCard', ['Yes', 'No'], card?.existingCreditCard, v => setHasCard(v === 'Yes'))}
      {hasCard && amount('Existing credit limit', 'existingCreditLimit', card?.existingCreditLimit)}
      {amount('Existing monthly EMI', 'existingMonthlyEMI', card?.existingMonthlyEMI)}
    </>}
    {code === 'FD-001' && <>
      {amount('Deposit amount', 'depositAmount', deposit?.depositAmount)}
      {choice('Tenure (months)', 'tenureMonths', [6, 12, 24, 36, 60], deposit?.tenureMonths)}
      {choice('Interest payout frequency', 'interestPayoutFrequency', ['Monthly', 'Quarterly', 'At Maturity'], deposit?.interestPayoutFrequency, setPayout)}
      {choice('Maturity instruction', 'maturityInstruction', maturity, deposit?.maturityInstruction)}
    </>}
    {(code === 'SAV-001' || code === 'FD-001') && <>
      <label>Nominee name (optional)<input name="nomineeName" maxLength={100} defaultValue={nominee?.nomineeName ?? ''}
        onChange={e => setHasNominee(!!e.target.value.trim())} /></label>
      {hasNominee && choice('Nominee relationship', 'nomineeRelationship', ['Parent', 'Spouse', 'Child', 'Sibling', 'Other'], nominee?.nomineeRelationship)}
    </>}
  </fieldset>
}
