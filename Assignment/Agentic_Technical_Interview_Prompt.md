# Technical Assessment

Time Expectation: 60-90 mins (or however long you feel you need to prepare)

Goal: We want to see how you approach system-level design, write production-ready code, and integrate modern AI capabilities. Given the time constraint, use your judgment to prioritize what matters most. You are highly encouraged to use AI code-assist tools (Claude Code, Cursor, Codex, etc.)

## Context

Our company has grown through acquisitions, resulting in disparate platforms. We are embarking on an initiative to align these systems to a standard data model, stream data to a cloud data lake (Snowflake on Azure), and build intelligent features for our customers.

Choose ONE of the following use cases to architect and partially implement:

### Use Case Option 1: Intelligent Event Monitoring & Triage

Business Problem: Our platform processes millions of B2B events and data payloads daily. Payload errors, integration failures, and workflow exceptions lead to downstream financial losses for our customers. Manual monitoring is reactive and slow.

The Goal: Architect an end-to-end event-driven pipeline to ingest logs/events from multiple sources.

The Code: Develop a specific endpoint that:

- Accepts a batch of semi structured error data, which should contain inconsistent data schemas
- Extracts the context
- Uses an LLM to classify the error
- Assigns a severity score
- Returns a validated, structured remediation suggestion
- Handles LLM failures gracefully

### Use Case Option 2: Agentic Anomaly Resolution

Business Problem: Expected daily data syncs from major enterprise partners occasionally fail silently, disrupting downstream analytics and reporting. Chasing down these missing syncs manually across thousands of partners is highly inefficient.

The Goal: Architect an autonomous system that detects these anomalies and takes action to reduce resolution latency without human intervention.

The Code: Develop a simple agentic API endpoint that:

- Receives an anomaly alert (e.g., "Partner X sync missing for 24 hours") with contextual metadata (partner tier, historical sync patterns, last known status)
- Uses LLM reasoning with tool calling to determine the appropriate multi-step response - the agent should be able to invoke at least 3 tools (e.g., check partner health status, send automated outreach, open internal ticket, escalate to human)
- Maintains a resolution trace showing the agent's reasoning chain and actions taken

## Required Deliverables

### System Architecture Diagram & Strategy (The "How"):

- Provide a high-level diagram (using a tool like Draw.io, Lucidchart, mermaid, or a clear whiteboard photo) outlining your end-to-end approach.
- Show how data moves from disparate systems, through ingestion, into the data lake (Snowflake), and how your AI service interacts with the ecosystem.
- Include a brief written section detailing how you would approach Load Testing this specific architecture conceptually.

### API Implementation:

- Implement the core AI endpoint for your chosen use case using a modern framework (you decide if you want to use serverless or container apps).
- Generate a small amount of mock/synthetic data within your code to Walkthroughnstrate how the endpoint functions.

### Testing:

- Include robust Unit and/or Integration tests for your API endpoint.

### Containerization & Deployment:

- Include a Dockerfile to containerize your application.
- Bonus/Optional (to show CI/CD mindset): Include a basic CI pipeline file (e.g., GitHub Actions .yml) or describe your CI/CD strategy in the README.

### Version Control:

- Host the code on a public repository, we will be looking at your commit history to understand your workflow and how you structure your commits.

## Evaluation Criteria

As a Principal Architect, you will be evaluated on:

- System Design Thinking: Does your architecture diagram reflect a scalable, modern, and resilient cloud ecosystem (leveraging Azure/Snowflake concepts)?
- AI Integration: How elegantly do you integrate LLM/Agentic concepts into a standard software engineering framework?
- Code Quality & Best Practices: Is the code clean, modular, and well-documented? Could another engineer easily inherit this codebase? (We look for good logging, typing, and error handling).
- Testing Rigor: Do your tests accurately validate the core logic?
- Evaluation criteria, prompt versioning, graceful degradation
- Include tradeoff documentation (DECISIONS.md or ADR) to explain your reasoning

## Environment & Constraints

- Hardware: A standard laptop is sufficient. No GPU is required.
- Tech Stack Context: While you can use the tools you are most comfortable with, our current target stack includes Python, Azure, Snowflake, modern CI/CD pipelines, and AI Code Assist tools.

