#!/usr/bin/env python3
import os
import sys
import time
from datetime import datetime, timezone

import requests
import yaml
from git import Repo

DISCORD_WEBHOOK_URL = os.environ.get("DISCORD_WEBHOOK_URL", None)
CHANGELOG_FILE = os.environ.get("CHANGELOG_FILE", "Resources/Changelog/ChangelogFarHorizons.yml")
DISCORD_ROLE_ID = os.environ.get("DISCORD_ROLE_ID", "1423332975688286308").strip() # Changelog ping role

TYPES_TO_EMOJI = {"Fix": "🐛", "Add": "🆕", "Remove": "❌", "Tweak": "⚒️"}

EMBED_DESCRIPTION_LIMIT = 4096
EMBED_TITLE_LIMIT = 256
MESSAGE_MAX_EMBEDS = 10
MESSAGE_CHAR_BUDGET = 5500
NO_PR = "no-pr"


def main():
    if not DISCORD_WEBHOOK_URL:
        print("No webhook URL; skipping send")
        return

    entries = get_changelog()
    if not entries:
        print("No new changelogs")
        return

    groups = group_entries(entries)
    embeds = [build_embed(key, group) for key, group in groups.items()]
    header = build_header(entries, len(groups))

    for i, batch in enumerate(batch_embeds(embeds)):
        payload = {
            "embeds": batch,
            "allowed_mentions": {"parse": []},
        }
        if i == 0:
            content = []
            if DISCORD_ROLE_ID:
                content.append(f"<@&{DISCORD_ROLE_ID}>")
                payload["allowed_mentions"]["roles"] = [DISCORD_ROLE_ID]
            if header:
                content.append(header)
            if content:
                payload["content"] = "\n".join(content)
        post_with_retries(payload)


def get_changelog():
    repo = Repo(".")

    diffs = repo.head.commit.parents[0].diff("HEAD", create_patch=True)
    patch_text_raw = ""
    for diff in diffs:
        if diff.a_path == diff.b_path == CHANGELOG_FILE:
            patch_text_raw = diff.diff.decode('utf-8')

    if patch_text_raw == "":
        return []

    patch = ""
    for line in patch_text_raw.splitlines():
        if line.startswith('+') and not line.startswith('+++'):
            patch += line[1:] + "\n"

    data = yaml.safe_load(patch) or []
    if isinstance(data, dict):
        data = data.get("Entries", [])

    return data


def group_entries(entries):
    groups = {}
    for entry in entries:
        url = (entry.get("url") or "").strip()
        if url:
            key = url.rstrip("/").split("/")[-1]
        else:
            key = f"{NO_PR}:{entry.get('author', 'Unknown')}"
        groups.setdefault(key, []).append(entry)
    return groups  # dicts keep insertion order, i.e. merge order


def build_header(entries, group_count):
    if group_count < 2:
        return None
    contributors = len({e.get("author", "Unknown") for e in entries})
    plural = "" if contributors == 1 else "s"
    return f"**Changelog update**: {group_count} updates from {contributors} contributor{plural}"


def to_discord_time(value):
    dt = None
    if isinstance(value, datetime):
        dt = value
    elif value:
        try:
            dt = datetime.fromisoformat(str(value))
        except ValueError:
            dt = None
    if dt is None:
        dt = datetime.now(timezone.utc)
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=timezone.utc)
    return dt.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def build_embed(key, entries):
    pr = None if key.startswith(NO_PR) else key
    authors = sorted({e.get("author", "Unknown") for e in entries})

    changes = [c for e in entries for c in e.get("changes", [])]

    lines = []
    for change in changes:
        emoji = TYPES_TO_EMOJI.get(change.get("type", ""), "❓")
        message = (change.get("message") or "").strip()
        if len(message) > 300:
            message = message[:297].rstrip() + "..."
        lines.append(f"{emoji} {message}")

    description = "\n".join(lines)
    if len(description) > EMBED_DESCRIPTION_LIMIT:
        cut = description[: EMBED_DESCRIPTION_LIMIT - 30]
        description = cut.rsplit("\n", 1)[0] + "\n*...truncated...*"

    title = ", ".join(authors)
    if len(title) > EMBED_TITLE_LIMIT:
        title = title[: EMBED_TITLE_LIMIT - 3].rstrip(", ") + "..."

    footer = "Far Horizons changelog"
    embed = {
        "title": title,
        "description": description,
        "timestamp": to_discord_time(entries[0].get("time")),
    }
    url = (entries[0].get("url") or "").strip()
    if pr and url:
        embed["url"] = url
        footer += f" · PR #{pr}"
    embed["footer"] = {"text": footer}
    return embed


def embed_size(embed):
    return (
        len(embed.get("title", ""))
        + len(embed.get("description", ""))
        + len(embed.get("footer", {}).get("text", ""))
    )


def batch_embeds(embeds):
    batch, size = [], 0
    for embed in embeds:
        s = embed_size(embed)
        if batch and (len(batch) >= MESSAGE_MAX_EMBEDS or size + s > MESSAGE_CHAR_BUDGET):
            yield batch
            batch, size = [], 0
        batch.append(embed)
        size += s
    if batch:
        yield batch


def post_with_retries(payload):
    attempt = 0
    while True:
        try:
            resp = requests.post(DISCORD_WEBHOOK_URL, json=payload, timeout=10)
            if resp.status_code == 429:
                attempt += 1
                if attempt > 20:
                    print("Too many rate limit retries; giving up", file=sys.stderr)
                    sys.exit(1)
                retry_after = resp.json().get("retry_after", 5)
                print(f"Rate limited; sleeping {retry_after}s (attempt {attempt})")
                time.sleep(retry_after)
                continue
            resp.raise_for_status()
            return
        except requests.exceptions.RequestException as e:
            attempt += 1
            if attempt > 5:
                print(f"Failed after retries: {e}", file=sys.stderr)
                return
            backoff = 2 ** attempt
            print(f"Request failed ({e}), backing off {backoff}s and retrying")
            time.sleep(backoff)


if __name__ == "__main__":
    main()