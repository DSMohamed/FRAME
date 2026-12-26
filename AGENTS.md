# FRAME maintenance

For every future change, update documentation and tests together with code. Log fixed errors and open limitations in CHANGELOG.md, sanitize examples and review the staged diff. Keep private projects, credentials, dependencies and builds out of Git. Commit each verified change under the configured repository identity and push to DSMohamed/FRAME when authorized. For each version bump, update the executable and MCP versions, build and test an isolated copy, create a matching annotated version tag and publish release notes. Verify the remote ref and report any failed step.
