# choco

## Tables

| Name                                                    | Columns | Comment                                                                                                                                                                   | Type       |
| ------------------------------------------------------- | ------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------- |
| [public.audit_logs](public.audit_logs.md)               | 17      | Append-only record of who did what to which object. One row per successful action of a user or the system; rows are never changed.                                        | BASE TABLE |
| [public.comment_reactions](public.comment_reactions.md) | 5       | Likes and dislikes that users give to comments, at most one per user and comment.                                                                                         | BASE TABLE |
| [public.comments](public.comments.md)                   | 11      | Comments that users write on posts.                                                                                                                                       | BASE TABLE |
| [public.conversations](public.conversations.md)         | 7       | Direct conversations between two users.                                                                                                                                   | BASE TABLE |
| [public.feedback_entries](public.feedback_entries.md)   | 14      | Bug reports and suggestions about the app that signed-in users send, waiting for or finished with an administrator's triage.                                              | BASE TABLE |
| [public.jobs](public.jobs.md)                           | 9       | Background work waiting to run, saved in the same transaction as the change that caused it. A row is deleted when its work succeeds and kept when it has failed for good. | BASE TABLE |
| [public.media](public.media.md)                         | 10      | Images that users upload.                                                                                                                                                 | BASE TABLE |
| [public.messages](public.messages.md)                   | 7       | Text messages that users send in direct conversations.                                                                                                                    | BASE TABLE |
| [public.notifications](public.notifications.md)         | 8       | Things that happened to a user, such as a new follower, shown to that user.                                                                                               | BASE TABLE |
| [public.post_likes](public.post_likes.md)               | 4       | Active likes that users give to posts.                                                                                                                                    | BASE TABLE |
| [public.posts](public.posts.md)                         | 7       | Text posts that users publish.                                                                                                                                            | BASE TABLE |
| [public.reports](public.reports.md)                     | 12      | Reports from users about a post or another user, waiting for or finished with a moderator's decision.                                                                     | BASE TABLE |
| [public.roles](public.roles.md)                         | 11      | Named sets of permissions that users can hold. Roles and their permissions can change while the system runs.                                                              | BASE TABLE |
| [public.user_blocks](public.user_blocks.md)             | 4       | Active blocks between users.                                                                                                                                              | BASE TABLE |
| [public.user_follows](public.user_follows.md)           | 4       | Active follow relationships between users.                                                                                                                                | BASE TABLE |
| [public.user_roles](public.user_roles.md)               | 5       | Roles assigned to users, besides the default role that every signed-in user has.                                                                                          | BASE TABLE |
| [public.users](public.users.md)                         | 14      | People who use choco-api. Sign-in lives in Clerk; each row is the local copy of one Clerk user.                                                                           | BASE TABLE |

## Stored procedures and functions

| Name                   | ReturnType | Arguments                              | Type     |
| ---------------------- | ---------- | -------------------------------------- | -------- |
| public.unaccent        | text       | regdictionary, text                    | FUNCTION |
| public.unaccent        | text       | text                                   | FUNCTION |
| public.unaccent_init   | internal   | internal                               | FUNCTION |
| public.unaccent_lexize | internal   | internal, internal, internal, internal | FUNCTION |

## Relations

```mermaid
erDiagram

"public.comment_reactions" }o--|| "public.users" : "FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.comment_reactions" }o--|| "public.comments" : "FOREIGN KEY (comment_id) REFERENCES comments(id) ON DELETE RESTRICT"
"public.comments" }o--|| "public.users" : "FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.comments" }o--|| "public.posts" : "FOREIGN KEY (post_id) REFERENCES posts(id) ON DELETE RESTRICT"
"public.comments" }o--o| "public.comments" : "FOREIGN KEY (parent_id) REFERENCES comments(id) ON DELETE RESTRICT"
"public.comments" }o--o| "public.comments" : "FOREIGN KEY (root_id) REFERENCES comments(id) ON DELETE RESTRICT"
"public.conversations" }o--|| "public.users" : "FOREIGN KEY (first_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.conversations" }o--|| "public.users" : "FOREIGN KEY (second_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.feedback_entries" }o--|| "public.users" : "FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.media" }o--|| "public.users" : "FOREIGN KEY (owner_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.messages" }o--|| "public.users" : "FOREIGN KEY (sender_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.messages" }o--|| "public.conversations" : "FOREIGN KEY (conversation_id) REFERENCES conversations(id) ON DELETE RESTRICT"
"public.notifications" }o--|| "public.users" : "FOREIGN KEY (actor_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.notifications" }o--|| "public.users" : "FOREIGN KEY (recipient_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.notifications" }o--o| "public.posts" : "FOREIGN KEY (post_id) REFERENCES posts(id) ON DELETE RESTRICT"
"public.notifications" }o--o| "public.comments" : "FOREIGN KEY (comment_id) REFERENCES comments(id) ON DELETE RESTRICT"
"public.post_likes" }o--|| "public.users" : "FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.post_likes" }o--|| "public.posts" : "FOREIGN KEY (post_id) REFERENCES posts(id) ON DELETE RESTRICT"
"public.posts" }o--|| "public.users" : "FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--|| "public.users" : "FOREIGN KEY (reporter_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--o| "public.users" : "FOREIGN KEY (resolved_by_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--o| "public.users" : "FOREIGN KEY (target_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--o| "public.posts" : "FOREIGN KEY (target_post_id) REFERENCES posts(id) ON DELETE RESTRICT"
"public.user_blocks" }o--|| "public.users" : "FOREIGN KEY (blocked_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_blocks" }o--|| "public.users" : "FOREIGN KEY (blocker_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_follows" }o--|| "public.users" : "FOREIGN KEY (followed_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_follows" }o--|| "public.users" : "FOREIGN KEY (follower_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_roles" }o--o| "public.users" : "FOREIGN KEY (assigned_by) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_roles" }o--|| "public.users" : "FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE"
"public.user_roles" }o--|| "public.roles" : "FOREIGN KEY (role_id) REFERENCES roles(id) ON DELETE CASCADE"
"public.users" }o--o| "public.users" : "FOREIGN KEY (suspended_by) REFERENCES users(id) ON DELETE RESTRICT"

"public.audit_logs" {
  varchar_32_ action
  uuid actor_id
  text__ actor_roles
  varchar_32_ actor_type
  uuid affected_user_id
  text__ affected_user_roles
  jsonb changes
  varchar_256_ client_id
  varchar_200_ detail
  uuid id
  inet ip_address
  timestamp_with_time_zone occurred_at
  varchar_500_ reason
  uuid target_id
  varchar_32_ target_type
  varchar_32_ trace_id
  varchar_512_ user_agent
}
"public.comment_reactions" {
  uuid comment_id FK
  uuid id
  timestamp_with_time_zone reacted_at
  varchar_16_ type
  uuid user_id FK
}
"public.comments" {
  uuid author_id FK
  varchar_500_ content
  timestamp_with_time_zone created_at
  timestamp_with_time_zone deleted_at
  integer depth
  uuid id
  boolean is_deleted
  timestamp_with_time_zone modified_at
  uuid parent_id FK
  uuid post_id FK
  uuid root_id FK
}
"public.conversations" {
  uuid first_user_id FK
  bigint first_user_last_read_sequence
  uuid id
  timestamp_with_time_zone last_activity_at
  bigint last_message_sequence
  uuid second_user_id FK
  bigint second_user_last_read_sequence
}
"public.feedback_entries" {
  uuid author_id FK
  varchar_32_ category
  varchar_64_ context_app_version
  varchar_32_ context_locale
  varchar_2048_ context_path
  varchar_32_ context_theme
  varchar_512_ context_user_agent
  integer context_viewport_height
  integer context_viewport_width
  timestamp_with_time_zone created_at
  uuid id
  varchar_2000_ message
  timestamp_with_time_zone modified_at
  varchar_32_ status
}
"public.jobs" {
  integer attempts
  timestamp_with_time_zone created_at
  timestamp_with_time_zone failed_at
  uuid id
  varchar_2000_ last_error
  timestamp_with_time_zone locked_until
  jsonb payload
  timestamp_with_time_zone run_after
  varchar_200_ type
}
"public.media" {
  varchar_32_ content_type
  timestamp_with_time_zone created_at
  uuid id
  timestamp_with_time_zone modified_at
  uuid owner_id FK
  bigint size
  varchar_16_ status
  varchar_26_ storage_token
  timestamp_with_time_zone upload_expires_at
  bigint variant_bytes
}
"public.messages" {
  uuid client_message_id
  varchar_2000_ content
  uuid conversation_id FK
  uuid id
  uuid sender_id FK
  timestamp_with_time_zone sent_at
  bigint sequence
}
"public.notifications" {
  uuid actor_id FK
  uuid comment_id FK
  timestamp_with_time_zone created_at
  uuid id
  uuid post_id FK
  timestamp_with_time_zone read_at
  uuid recipient_id FK
  varchar_32_ type
}
"public.post_likes" {
  uuid id
  timestamp_with_time_zone liked_at
  uuid post_id FK
  uuid user_id FK
}
"public.posts" {
  uuid author_id FK
  varchar_500_ content
  timestamp_with_time_zone created_at
  timestamp_with_time_zone deleted_at
  uuid id
  boolean is_deleted
  timestamp_with_time_zone modified_at
}
"public.reports" {
  timestamp_with_time_zone created_at
  varchar_500_ details
  uuid id
  varchar_32_ outcome
  varchar_32_ reason
  uuid reporter_id FK
  timestamp_with_time_zone resolved_at
  uuid resolved_by_id FK
  varchar_32_ status
  uuid target_post_id FK
  varchar_32_ target_type
  uuid target_user_id FK
}
"public.roles" {
  varchar_16_ color
  timestamp_with_time_zone created_at
  varchar_200_ description
  varchar_16_ icon
  uuid id
  boolean is_default
  timestamp_with_time_zone modified_at
  uuid modified_by
  varchar_64_ name
  varchar_64___ permissions
  varchar_64_ system_key
}
"public.user_blocks" {
  timestamp_with_time_zone blocked_at
  uuid blocked_user_id FK
  uuid blocker_id FK
  uuid id
}
"public.user_follows" {
  timestamp_with_time_zone followed_at
  uuid followed_user_id FK
  uuid follower_id FK
  uuid id
}
"public.user_roles" {
  timestamp_with_time_zone assigned_at
  uuid assigned_by FK
  uuid id
  uuid role_id FK
  uuid user_id FK
}
"public.users" {
  varchar_2048_ avatar_url
  varchar_160_ bio
  timestamp_with_time_zone created_at
  timestamp_with_time_zone deleted_at
  varchar_256_ display_name
  uuid id
  varchar_64_ identity_id
  timestamp_with_time_zone identity_updated_at
  boolean is_deleted
  timestamp_with_time_zone modified_at
  timestamp_with_time_zone suspended_at
  uuid suspended_by FK
  varchar_150_ suspension_reason
  varchar_64_ username
}
```

---

> Generated by [tbls](https://github.com/k1LoW/tbls)
