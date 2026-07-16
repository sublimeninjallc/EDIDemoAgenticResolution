# Agentic Anomaly Resolution PRD

## Purpose

I use this document to record the product discovery work that informs the solution requirements and stack decisions for the Agentic Anomaly Resolution Platform. I keep it separate from the solution design document so requirements, assumptions, and stack fit stay easy to review.

The solution design document is:

- `assignment/Agentic_Anomaly_Resolution_SD.md`

---

## Discovery Inputs

I base the solution on a generic enterprise integration environment with the following constraints and assumptions:

- backend services use a mature, strongly typed enterprise runtime;
- the API surface is RESTful and easy to inspect through OpenAPI/Swagger;
- operational persistence supports relational modeling, queryability, audit records, and migrations;
- the UI supports a focused operational dashboard with a short implementation path;
- the local run is repeatable without cloud credentials;
- a standard laptop is sufficient for the local implementation;
- production-ready code quality is expected even when the runtime is local;
- sample data is small, deterministic, and embedded in the codebase or local fixtures;
- the cloud architecture supports event-driven ingestion, durable work queues, operational state, and analytical history;
- the messaging layer stays provider-agnostic, with brokered streaming treated as a future option rather than part of the assessment build;
- structured logging is required, and a local OpenSearch container is a reasonable local sink for Serilog output;
- AI behavior is bounded by typed contracts, deterministic fallback, tool policies, and audit traces;
- agent reasoning goes through a provider abstraction so Azure AI Foundry can host the runtime agent or model deployment behind a clean interface;
- the Foundry deployment acts as the reasoning engine while the .NET app stays responsible for orchestration, validation, tool policy, persistence, and trace storage;
- analytical event history is separated from active operational state.

---

## Platform Assumptions

I target an enterprise integration platform with:

- B2B transaction exchange;
- EDI, API, webhook, ERP connector, and file-based integration patterns;
- high-volume partner event streams;
- operational incident or anomaly workflows;
- cloud-hosted services;
- analytical reporting and trend analysis;
- AI-assisted triage and resolution workflows.

I keep these assumptions vendor-agnostic so the architecture can be applied to any integration-heavy B2B platform with similar operational characteristics.

### Representative Public Integration Examples

The public website shows the platform is built to connect retailers, marketplaces, ERP systems, suppliers, customers, logistics partners, and 3PLs. Representative examples visible on the public site include Walmart Marketplace, Amazon Marketplace, eBay Marketplace, Google Marketplace, and named retail partner integrations such as Cph Advantage and Wulvern Housing.

---

## Glossary of Terms

| Term | Meaning |
| --- | --- |
| B2B | Business-to-business. In this context, automated document and data exchange between companies. |
| EDI | Electronic Data Interchange. Structured electronic exchange of business documents such as purchase orders, acknowledgements, shipment notices, invoices, and inventory updates. |
| Trading Partner | A business entity that exchanges documents or operational data through EDI, API, file transfer, or another integration method. |
| ERP | Enterprise Resource Planning system. The system of record for business processes such as orders, inventory, accounting, fulfillment, and invoicing. |
| Connector | Integration component that moves data between an external source and the platform, such as an ERP connector, API connector, webhook listener, or SFTP file process. |
| Data Lake | Analytical storage destination used for large-scale reporting, trends, model improvement, and historical event analysis. |
| Snowflake | Cloud analytical data platform used here as the target data lake destination for canonical event history. |
| ANSI X12 | EDI standard widely used in North America. Common examples include 850, 855, 856, 810, and 997. |
| EDIFACT | International EDI standard commonly used across regions and industries outside North America. |
| EANCOM | GS1 subset of EDIFACT commonly used in retail and supply chain scenarios. |
| Tradacoms | Legacy EDI standard associated with UK retail. |
| XML / GS1 XML | XML-based business document formats used for flexible web-oriented integrations and GS1-standardized document exchange. |
| EDI 850 | Purchase Order. Buyer sends an order to a supplier. |
| EDI 855 | Purchase Order Acknowledgement. Supplier confirms, rejects, or changes an order. |
| EDI 856 | Advance Ship Notice. Supplier communicates shipment and packing details before delivery. |
| EDI 810 | Invoice. Supplier requests payment for delivered goods or services. |
| EDI 846 | Inventory Inquiry/Advice. Communicates inventory availability or inventory status. |
| EDI 997 | Functional Acknowledgement. Receiver confirms syntactic receipt or acceptance of an EDI transaction. |
| Control Number | Identifier used to correlate EDI interchange, group, or transaction messages and acknowledgements. |
| Acknowledgement | Confirmation message that indicates receipt, syntactic acceptance, business acceptance, rejection, or changes. |
| Mapping | Transformation logic that converts a partner-specific document format into a canonical/internal model or ERP-ready format. |
| Translation | Conversion between EDI/data formats, standards, or partner-specific schemas. |
| Canonical Event | Normalized internal representation of an operational signal regardless of source format. |
| Anomaly | Meaningful deviation from expected behavior, including absence of an expected sync, acknowledgement, or document flow. |
| Remediation | Suggested or executed action intended to reduce or resolve operational impact. |
| Resolution Trace | Auditable sequence of evidence, tool calls, decisions, action results, confidence, and escalation status. |

---

## Supported Integration Formats

I assume multiple document and event formats instead of one uniform schema.

| Format / Standard | Typical Use | Design Impact |
| --- | --- | --- |
| ANSI X12 | North American B2B EDI transactions such as 850, 855, 856, 810, 846, and 997. | Requires parsing transaction set, control numbers, partner identifiers, acknowledgements, and document-specific fields. |
| EDIFACT | International EDI transactions across regions and industries. | Requires standard-aware parsing and mapping into the same canonical event model used by X12. |
| EANCOM | GS1 retail/supply chain subset of EDIFACT. | Requires support for retail and supply-chain specific message semantics. |
| Tradacoms | Legacy UK retail EDI. | Requires legacy format handling and partner-specific mapping. |
| XML / GS1 XML | XML-based business documents and web-oriented integrations. | Requires schema validation, XML parsing, and canonical transformation. |
| REST API / Webhook JSON | Modern system-to-system events and partner callbacks. | Requires JSON schema validation, idempotency, authentication context, and correlation identifiers. |
| SFTP / Flat File / CSV | Batch files, scheduled partner drops, and legacy integrations. | Requires file arrival monitoring, parsing, retry rules, and missing-file anomaly detection. |

My key architecture goal is not to implement every parser in the assessment. The goal is to prove that disparate formats can be normalized into a canonical event contract before triage and agentic resolution.

```mermaid
flowchart LR
    raw[Raw operational signals<br/>ANSI X12 / EDIFACT / EANCOM<br/>Tradacoms / XML / JSON<br/>ERP connector events<br/>API/webhook failures<br/>SFTP or flat-file jobs]
    triage[Option 1<br/>Event Monitoring and Triage]
    contract[Trusted triage contract<br/>Normalized event<br/>Error category<br/>Severity<br/>Remediation hint<br/>Fallback status<br/>Source evidence]
    resolver[Option 2<br/>Agentic Anomaly Resolution]
    tools[Operational tools<br/>Partner health check<br/>Sync history lookup<br/>Ticket creation<br/>Partner notification<br/>Human escalation]
    trace[Resolution trace<br/>Evidence<br/>Tool calls<br/>Decision summary<br/>Final action<br/>Audit metadata]

    raw --> triage
    triage --> contract
    contract --> resolver
    resolver --> tools
    tools --> resolver
    resolver --> trace
```

---

## Final Stack Decision

| Layer | Selected Technology | Technical Reason |
| --- | --- | --- |
| Backend runtime | .NET 10 LTS | Current long-term support runtime with strong typing, mature API hosting, dependency injection, observability support, and enterprise deployment options. The design avoids version-specific coupling and can be retargeted to .NET 8 if required by an environment standard. |
| API framework | ASP.NET Core Web API | Supports RESTful services, OpenAPI/Swagger, middleware, typed configuration, dependency injection, async processing, and testable service boundaries. |
| Language | C# | Strong type system, mature tooling, solid async support, maintainable domain modeling, and broad enterprise adoption. |
| Data access | EF Core code-first | Supports domain-first modeling, migrations, testability, and schema evolution from code. |
| Operational database | SQL Server locally, Azure SQL target | Relational persistence is appropriate for active anomalies, normalized events, resolution traces, audit records, and operational queries. |
| UI framework | React with TypeScript and Vite | Provides a fast implementation path for a focused operational dashboard while preserving type safety and component-based structure. |
| Local runtime | Docker Compose | Enables a repeatable local run with API, UI, SQL Server, synthetic data, and mock AI fallback. I evaluated Redpanda as a future visibility/transport option, but I am reducing the assessment build to React-only visibility over persisted application data. |
| Messaging target | Kafka-compatible event streaming plus durable command queue abstraction | Kafka fits Kubernetes-centered event streaming; Azure Event Hubs can be used through its Kafka-compatible endpoint; Service Bus, RabbitMQ, or Kafka retry/DLQ topics can support durable command workflows. |
| Analytics target | Snowflake on Azure | Provides a scalable analytical destination for canonical event history, reporting, trend detection, and model improvement. The local run represents this path through mock export or simulated ingestion. |
| CI/CD | GitHub Actions for assessment workflow, Azure DevOps as enterprise alternative | GitHub Actions is sufficient for repository-level validation; Azure DevOps remains a compatible enterprise delivery target. |

---

## Stack Fit

| Area | Assessment Stack | Technical Fit |
| --- | --- | --- |
| Backend | .NET 10 LTS, C#, ASP.NET Core Web API | Strong fit for REST APIs, domain services, background processing, dependency injection, and testable enterprise code. |
| Database | SQL Server locally, Azure SQL target | Strong fit for operational state, audit traces, transactional updates, and queryable resolution history. |
| Frontend | React, TypeScript, Vite | Strong fit for a focused dashboard, typed API contracts, and quick iteration. |
| Cloud | Azure target architecture | Strong fit for containerized services, managed SQL, event ingestion, durable queues, secrets, and observability. |
| Messaging | Not in assessment build; evaluated as a future option | I evaluated Redpanda/Kafka-compatible streaming for transport and message visibility, but I am not including it in the first-pass implementation. |
| AI / agents | LLM-assisted classification, tool calling, fallback behavior, audit trace | Strong fit for bounded operational automation where model output must be validated and explainable. |
| Analytics | Mock export locally; Snowflake target architecture | Good fit for reporting, trend detection, model improvement, and long-term analytical event history. |
| EF Core code-first | EF Core migrations and domain modeling | Reasonable implementation choice for .NET and relational operational persistence. |
| Vite | React build tooling | Walkthrough-oriented build choice with low setup cost and fast local iteration. |
| GitHub Actions | Walkthrough CI workflow | Appropriate for assessment-level validation; enterprise CI/CD can be mapped to another delivery platform. |

---

## Frontend State Management Decision

The UI has a narrow workflow:

1. View anomalies.
2. Select one anomaly.
3. Call the API.
4. Display triage, tool calls, confidence, actions, and audit trace.

Because the state model is small and easy to reason about, the implementation will use:

- React component state;
- an NSwag-generated typed API client for the React app;
- explicit loading and error states;
- no Redux;
- no TanStack Query.

TanStack Query or another server-state library would become appropriate if the UI grows into multiple screens with shared server state, polling, retries, cache invalidation, or background refresh. For this technical exercise, adding that dependency would increase explanation cost without proving the core architecture.

---

## Agent Provider Strategy

I keep the implementation agent-provider agnostic. my application owns the business workflow, tool policy, operational persistence, and resolution trace. Agent reasoning goes through a provider interface.

| Provider | Role |
| --- | --- |
| Deterministic provider | Default test and CI provider. Produces stable plans and fallback outputs without network dependencies. |
| Local/direct model provider | Not used in the assessment build. The runtime provider is Azure AI Foundry. |
| Azure AI Foundry provider | Runtime agent or model deployment for model access, tracing, evaluation, prompt/model versioning, monitoring, and governance. |

My configured provider does not change the external API contract, tool registry, policy checks, or persistence model.

---

## Alternative Stack Considered

Python/FastAPI would also satisfy the core assessment requirements, but it was not selected as the primary stack.

The comparison came down to four practical filters:

- requirements fit, including API shape, observability, testing, and production-readiness;
- cost effectiveness for a local-first assessment with optional cloud expansion;
- scalability for event-driven workflows, background processing, and future Azure/Snowflake integration;
- operational fit, including the assumption that the surrounding ecosystem is already comfortable with .NET, Azure, and enterprise integration patterns.

On that basis, the selected stack stays with .NET, C#, ASP.NET Core, React, SQL Server locally, Azure SQL as the target, and Kafka-compatible event streaming. That combination gives me strong typing, clear service boundaries, low-friction local execution, and a clean path to managed services later.

The assumption about team and company familiarity is intentionally conservative. I am not claiming the entire organization is standardized on this stack; I am stating that the selected stack is widely understandable in enterprise integration work and minimizes avoidable explanation cost during the assessment.

---

## Production-Ready Local Execution

I run the solution locally, but I do not treat it as disposable production-ready code. my local environment is the proving ground for production-ready engineering practices:

- typed request and response contracts;
- OpenAPI/Swagger documentation and client generation support;
- structured logging;
- Serilog output shipped to OpenSearch locally;
- controlled error handling;
- deterministic fallback behavior;
- schema validation for model outputs;
- unit and integration tests;
- Dockerfile and Docker Compose;
- configuration through environment variables;
- no committed secrets;
- ADRs or decision records;
- CI workflow for build and tests.

I represent infrastructure services such as Kafka-compatible event streaming, durable command queues, Azure SQL, Snowflake, and OpenSearch through architecture, contracts, and adapters. my local implementation proves that the application boundaries are ready to swap mock infrastructure for managed services later.

---

## Synthetic Data Scope

My local implementation includes enough mock data to Walkthroughnstrate behavior, not a large generated dataset.

| Fixture | Recommended Count | Reason |
| --- | --- | --- |
| Trading partners | 2 | Enough to show one happy path and one failure or edge case without overbuilding the walkthrough. |
| Raw events | 8-12 | Enough to show inconsistent schemas and multiple source systems. |
| Anomaly alerts | 4-6 | Enough to Walkthroughnstrate several resolution paths. |
| Historical sync records | 10-20 | Enough to support last-known status and trend-based severity. |
| Mock tool responses | 3-5 sets | Enough to prove tool calling and fallback paths. |
| Analytical export rows | 5-10 | Enough to show the Snowflake handoff contract without provisioning Snowflake. |

I keep sample data deterministic so tests and Walkthroughs are repeatable.

---

## Working References

I keep this list here as a working reference set until I decide what belongs in the final package.

- TrueCommerce, [Global EDI Format Coverage](https://www.truecommerce.com/integrations/edi-supported-formats/)
- TrueCommerce, [Retail Partners EDI Integration](https://www.truecommerce.com/trading-partner-network/retail-partners/)
- TrueCommerce, [Marketplace Integrations for EDI & Order Processing](https://www.truecommerce.com/integrations/marketplaces/)
- TrueCommerce, [ERP Integrations That Connect Your Supply Chain](https://www.truecommerce.com/integrations/erp/custom-integration/)
- TrueCommerce, [Walmart Marketplace integration press release](https://www.truecommerce.com/press-release/truecommerce-integrates-with-walmart-marketplace-for-accelerated-online-order-fulfillment/)
- Microsoft Learn, [ASP.NET Core documentation](https://learn.microsoft.com/en-us/aspnet/core/)
- Microsoft Learn, [Entity Framework Core documentation](https://learn.microsoft.com/en-us/ef/core/)
- Microsoft Azure Architecture Center, [Event-driven architecture style](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)
- Microsoft Learn, [Azure Container Apps documentation](https://learn.microsoft.com/en-us/azure/container-apps/)
- Microsoft Learn, [Azure Event Hubs documentation](https://learn.microsoft.com/en-us/azure/event-hubs/)
- Microsoft Learn, [Azure Service Bus Messaging documentation](https://learn.microsoft.com/en-us/azure/service-bus-messaging/)
- Microsoft Learn, [Deploy Kafka with Strimzi on Azure Kubernetes Service](https://learn.microsoft.com/en-us/azure/aks/kafka-deploy)
- Apache Kafka Documentation, [Kafka documentation](https://kafka.apache.org/documentation/)
- Microsoft Learn, [Azure SQL Database documentation](https://learn.microsoft.com/en-us/azure/azure-sql/database/)
- Snowflake Documentation, [Snowpipe Streaming](https://docs.snowflake.com/en/user-guide/snowpipe-streaming/data-load-snowpipe-streaming-overview)
- IBM, [What Is EDI: Electronic Data Interchange?](https://www.ibm.com/think/topics/edi-electronic-data-interchange)
- OpenAI, [Reasoning models](https://developers.openai.com/api/docs/guides/reasoning)
- OpenAI, [Using GPT-5.5](https://developers.openai.com/api/docs/guides/latest-model)

