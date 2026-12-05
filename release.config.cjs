// semantic-release: versions are worked out from Conventional Commit messages
// (fix: -> patch, feat: -> minor, "BREAKING CHANGE" / feat!: -> major).
//
//   main -> stable releases (v1.4.0),        channel "stable"
//   beta -> pre-releases    (v1.5.0-beta.3), channel "beta"
//
// The channel name is passed straight to Velopack's --channel by .github/workflows/ci.yml,
// and the app's update setting uses the same two names.
module.exports = {
  branches: [
    { name: "main", channel: "stable" },
    { name: "beta", channel: "beta", prerelease: "beta" },
  ],
  tagFormat: "v${version}",
  plugins: [
    "@semantic-release/commit-analyzer",
    "@semantic-release/release-notes-generator",
    [
      "@semantic-release/github",
      // No issue/PR comments or labels, so the release job only needs `contents: write`.
      { successComment: false, failComment: false, releasedLabels: false },
    ],
  ],
};
