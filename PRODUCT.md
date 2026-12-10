# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- Employees use the system to record attendance, check their own records, submit personnel requests, and follow approval progress.
- Supervisors review requests from their teams and approve or return them with comments.
- HR staff maintain shifts and employee schedules, review attendance exceptions, and export records.
- System administrators maintain accounts, roles, forms, and approval workflows.

## Product Purpose

An internal company system that connects employee attendance and personnel requests to manager approvals and HR operations. The first delivery is the redesigned desktop web application. A native mobile app follows the web phase.

Success means employees can complete common attendance and request tasks, supervisors can understand and resolve their approval queue, and HR can maintain schedules and investigate attendance exceptions without relying on paper or disconnected records.

## Positioning

The intended product mechanism is a shared, traceable process linking attendance events, personnel requests, approvals, and HR schedule records. Original punch events remain traceable when an approved correction is added.

## Operating Context

- The system is for internal company use by employees, supervisors, HR staff, and administrators.
- The desktop web application is the first phase; the native Android/iOS app is a later phase using the same service APIs.
- Employees record clock-in and clock-out events and can submit leave, overtime, business travel, and punch-correction requests.
- Supervisors process requests; HR staff maintain shift templates and employee schedule assignments and review unpaired punch events.
- Company workday, leave, overtime, location, and retention rules have not yet been confirmed and must not be inferred as approved policy.

## Capabilities and Constraints

- The existing product has form submissions, approval workflows, an inbox, request history, workflow/form administration, personnel administration, and audit records.
- The attendance phase adds web punch events, personal attendance queries, shift/schedule administration, leave/overtime/travel/correction requests, approval handling, exception queries, and CSV exports.
- Approved punch correction appends a correction event and keeps the original punch event.
- Automatic payroll, a daily work-hour calculation engine, and leave entitlement accounting are outside the approved first phase.
- The current implementation uses a .NET web application and JavaScript client. Local development uses a persistent SQLite database; the company environment will use an empty SQL Server schema with required defaults. Local SQLite business data is not transferred to the company database.
- The user has rejected the existing screen design and requested a new design for the whole desktop application. Existing UI composition, navigation, and visual styling are not approved design constraints.

## Evidence on Hand

- Product functions and routes are present in `src/ApprovalFlow.Web/ClientApp` and server APIs under `src/ApprovalFlow.Web`.
- The repository contains a `tlsmart-logo.png` asset and existing TLSmart naming in HTML. The user has not confirmed that this logo or the existing visual identity must be retained in the redesign.
- The user has delegated a comprehensive redesign of the whole desktop application. They have not supplied an itemized list of incumbent usability defects; inspect the complete workflow and design the improvements rather than attributing an invented defect list to the user.

## Product Principles

- Show each user's next useful action and current work state clearly.
- Keep requests, decisions, and attendance history traceable to the person and event that created them.
- Give employees, supervisors, HR, and administrators only the data and controls required for their role.
- Make company policy configurable or explicit; do not silently invent attendance or leave rules.
- Design the web product as a fresh work experience rather than inheriting the rejected incumbent screen design.
