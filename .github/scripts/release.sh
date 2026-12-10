#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TOOLS_PY="${SCRIPT_DIR}/release_tools.py"

validate_version() {
  if [[ "${GITHUB_REF}" != "refs/heads/main" ]]; then
    echo "::error::Release workflow must be run from the 'main' branch (got '${GITHUB_REF}')."
    exit 1
  fi

  local raw version tag tag_commit tag_parent head_parent
  raw="${INPUT_VERSION#"${INPUT_VERSION%%[![:space:]]*}"}"
  raw="${raw%"${raw##*[![:space:]]}"}"
  version="${raw#v}"
  if [[ ! "${version}" =~ ^[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$ ]]; then
    echo "::error::Version '${INPUT_VERSION}' is not a valid numeric version (expected e.g. 0.1.1 or 0.1.1.0)."
    exit 1
  fi

  tag="v${version}"
  if tag_commit="$(git rev-parse --verify --quiet "refs/tags/${tag}^{commit}")"; then
    if [[ "${tag_commit}" != "${GITHUB_SHA}" ]]; then
      # A completed release places the catalog commit on top of GITHUB_SHA;
      # an interrupted run may still have the tag on HEAD^ before moving it.
      tag_parent="$(git rev-parse --verify --quiet "${tag_commit}^" || true)"
      head_parent="$(git rev-parse --verify --quiet HEAD^ || true)"
      if [[ "${tag_parent}" == "${GITHUB_SHA}" &&
            "$(git log -1 --format=%s "${tag_commit}")" == "chore(release): ${tag}" ]] &&
         git diff --quiet "${GITHUB_SHA}" "${tag_commit}" -- . \
            ':(exclude)pluginmaster.json' ":(exclude)${CSPROJ_PATH}" ":(exclude)${CHANGELOG_PATH}" ":(exclude)${CHANGELOG_ZH_PATH}"; then
        :
      elif [[ "${tag_commit}" == "${head_parent}" &&
              "$(git log -1 --format=%s)" == "chore(release): ${tag}" ]] &&
           git diff --quiet "${tag_commit}" HEAD -- . \
              ':(exclude)pluginmaster.json' ":(exclude)${CSPROJ_PATH}" ":(exclude)${CHANGELOG_PATH}" ":(exclude)${CHANGELOG_ZH_PATH}"; then
        :
      else
        echo "::error::Tag '${tag}' already points to a different source commit (${tag_commit})."
        exit 1
      fi
    fi
  else
    git tag "${tag}" "${GITHUB_SHA}"
    git push origin "refs/tags/${tag}"
  fi

  echo "tag=${tag}" >> "${GITHUB_OUTPUT}"
  echo "version=${version}" >> "${GITHUB_OUTPUT}"
}

prepare_release() {
  local release release_id asset asset_state asset_id
  if ! release="$(gh release view "${TAG}" --json databaseId,isDraft)"; then
    gh release create "${TAG}" --title "${TAG}" --draft --verify-tag --generate-notes
    release="$(gh release view "${TAG}" --json databaseId,isDraft)"
  fi

  release_id="$(jq -er '.databaseId' <<< "${release}")"
  asset="$(gh api --paginate "repos/${GITHUB_REPOSITORY}/releases/${release_id}/assets" \
    --jq '.[] | select(.name == "latest.zip")')"
  asset_state="$(jq -r '.state // empty' <<< "${asset}")"
  case "${asset_state}" in
    uploaded)
      echo "upload=false" >> "${GITHUB_OUTPUT}"
      ;;
    starter)
      # GitHub can leave an empty placeholder after an interrupted upload.
      asset_id="$(jq -er '.id' <<< "${asset}")"
      gh api --method DELETE "repos/${GITHUB_REPOSITORY}/releases/assets/${asset_id}"
      echo "upload=true" >> "${GITHUB_OUTPUT}"
      ;;
    '')
      echo "upload=true" >> "${GITHUB_OUTPUT}"
      ;;
    *)
      echo "::error::Unexpected state of latest.zip: ${asset_state}."
      exit 1
      ;;
  esac
  echo "draft=$(jq -r '.isDraft' <<< "${release}")" >> "${GITHUB_OUTPUT}"
}

download_dalamud() {
  local dalamud_dir download_url
  dalamud_dir="${RUNNER_TEMP}/dalamud"
  mkdir -p "${dalamud_dir}"
  download_url="$(curl -fsSL 'https://kamori.goats.dev/Dalamud/Release/VersionInfo?track=release' | jq -r '.downloadUrl')"
  if [[ -z "${download_url}" || "${download_url}" == "null" ]]; then
    echo "::error::Failed to resolve Dalamud downloadUrl from VersionInfo."
    exit 1
  fi
  curl -fsSL "${download_url}" -o "${RUNNER_TEMP}/dalamud.zip"
  unzip -q "${RUNNER_TEMP}/dalamud.zip" -d "${dalamud_dir}"
  test -f "${dalamud_dir}/Dalamud.dll"
  echo "DALAMUD_HOME=${dalamud_dir}" >> "${GITHUB_ENV}"
}

build_release() {
  local icon_url
  icon_url="https://raw.githubusercontent.com/${GITHUB_REPOSITORY}/main/src/Data/icon.png"
  dotnet restore ./FFXIVMomoTalk.slnx --locked-mode
  dotnet build "${CSPROJ_PATH}" -c Release -p:ContinuousIntegrationBuild=true -p:IconUrl="${icon_url}"
  python3 "${TOOLS_PY}" inject-manifest "${ZIP_PATH}" "${CHANGELOG_PATH}" "${TAG}" --changelog-zh "${CHANGELOG_ZH_PATH}"
  unzip -tq "${ZIP_PATH}"
}

publish_release() {
  if [[ "${UPLOAD_ASSET}" == "true" ]]; then
    gh release upload "${TAG}" "${ZIP_PATH}"
  fi

  local current_notes updated_notes status
  current_notes="${RUNNER_TEMP}/current-release-notes.md"
  updated_notes="${RUNNER_TEMP}/updated-release-notes.md"
  gh release view "${TAG}" --json body --jq '.body' > "${current_notes}"
  if python3 "${TOOLS_PY}" merge-release-notes "${CHANGELOG_PATH}" "${CHANGELOG_ZH_PATH}" "${TAG}" "${current_notes}" "${updated_notes}"; then
    gh release edit "${TAG}" --notes-file "${updated_notes}" --verify-tag
  else
    status=$?
    if [[ "${status}" -ne 10 ]]; then
      exit "${status}"
    fi
  fi

  if [[ "${IS_DRAFT}" == "true" ]]; then
    gh release edit "${TAG}" --draft=false --verify-tag
  fi
}

point_tag_to() {
  local target_commit="$1"
  git tag -f "${TAG}" "${target_commit}"
  git push --force origin "refs/tags/${TAG}"
  gh release edit "${TAG}" --target "${target_commit}" --verify-tag
}

finalize_release() {
  local icon_url download_url published_zip published_manifest catalog published_at last_update main_commit release_date release_commit
  icon_url="https://raw.githubusercontent.com/${GITHUB_REPOSITORY}/main/src/Data/icon.png"
  download_url="https://github.com/${GITHUB_REPOSITORY}/releases/download/${TAG}/latest.zip"
  published_zip="${RUNNER_TEMP}/published-latest.zip"
  published_manifest="${RUNNER_TEMP}/FFXIVMomoTalk.json"
  catalog="${RUNNER_TEMP}/pluginmaster.json"

  curl -fsSL --retry 5 --retry-all-errors --retry-max-time 90 --max-time 90 \
    "${download_url}" -o "${published_zip}"
  if [[ "${UPLOAD_ASSET}" == "true" ]]; then
    cmp "${ZIP_PATH}" "${published_zip}"
  fi
  unzip -tq "${published_zip}"
  unzip -Z1 "${published_zip}" | grep -Fx 'FFXIVMomoTalk.dll' >/dev/null
  unzip -p "${published_zip}" FFXIVMomoTalk.json > "${published_manifest}"
  jq -e --arg version "${VERSION}" '
    def assembly_version: split(".") | map(tonumber) | if length == 3 then . + [0] else . end;
    .InternalName == "FFXIVMomoTalk" and
    (.AssemblyVersion | assembly_version) == ($version | assembly_version)
  ' "${published_manifest}" >/dev/null

  published_at="$(gh release view "${TAG}" --json publishedAt --jq '.publishedAt')"
  last_update="$(date -d "${published_at}" +%s)"
  jq --arg icon "${icon_url}" \
     --arg dl "${download_url}" \
     --argjson updated "${last_update}" \
     '[. + {
       IconUrl: $icon,
       DownloadLinkInstall: $dl,
       DownloadLinkUpdate: $dl,
       DownloadLinkTesting: $dl,
       LastUpdate: $updated
     }]' \
     "${published_manifest}" > "${catalog}"

  git fetch origin refs/heads/main
  main_commit="$(git rev-parse FETCH_HEAD)"
  if git show "${main_commit}:pluginmaster.json" | cmp -s - "${catalog}"; then
    if [[ "$(git log -1 --format=%s "${main_commit}")" == "chore(release): ${TAG}" &&
          "$(git rev-parse --verify --quiet "refs/tags/${TAG}^{commit}" || true)" != "${main_commit}" ]]; then
      point_tag_to "${main_commit}"
    fi
    echo "The public catalog already points to the verified release."
    exit 0
  fi
  if [[ "${main_commit}" != "${GITHUB_SHA}" ]]; then
    echo "::error::Main advanced since this release started. The verified ZIP is published; the catalog was not changed."
    exit 1
  fi

  git config user.name "github-actions[bot]"
  git config user.email "41898282+github-actions[bot]@users.noreply.github.com"

  release_date="$(date -u -d "${published_at}" +%Y-%m-%d)"
  python3 "${TOOLS_PY}" roll-changelogs "${TAG}" "${release_date}" "https://github.com/${GITHUB_REPOSITORY}" "${CHANGELOG_PATH}" "${CHANGELOG_ZH_PATH}"

  cp "${catalog}" pluginmaster.json
  git add "${CSPROJ_PATH}" "${CHANGELOG_PATH}" "${CHANGELOG_ZH_PATH}" pluginmaster.json
  git commit -m "chore(release): ${TAG}"
  release_commit="$(git rev-parse HEAD)"
  git push origin HEAD:refs/heads/main
  point_tag_to "${release_commit}"
}

case "${1:-}" in
  validate-version) validate_version ;;
  prepare-release) prepare_release ;;
  download-dalamud) download_dalamud ;;
  build-release) build_release ;;
  publish-release) publish_release ;;
  finalize-release) finalize_release ;;
  *)
    echo "Usage: $0 {validate-version|prepare-release|download-dalamud|build-release|publish-release|finalize-release}" >&2
    exit 2
    ;;
esac
