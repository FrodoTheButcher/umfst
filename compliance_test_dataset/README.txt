COMPLIANCE VALIDATION TEST DATASET

Three synthetic clients, one policy PDF and three document PDFs each.
1. Create each client using clients.json or its credentials.json. These credentials are test-only, not real accounts.
2. Upload only that client's policies.pdf into the policy index.
3. Validate each PDF in that client's documents folder independently.
4. Compare with expected_results.json. Do not upload this answer key to the model or index.

Labels: violated = explicit breach or missing required field; compliant = affirmative evidence of compliance; not_applicable = out of scope or no relevant data. Overall FAIL if any violation.
The documents are intentionally simple, text-based, one-page PDFs in English. All names, identifiers and secrets are synthetic.
Tenant isolation test: verify that policies from other clients never appear in results. For example, Northstar has no invoice rules and BlueLedger has no database TLS rules.
