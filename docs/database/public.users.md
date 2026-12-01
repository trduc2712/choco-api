# public.users

## Description

People who use choco-api. Sign-in lives in Clerk; each row is the local copy of one Clerk user.

## Columns

| Name                | Type                     | Default | Nullable | Children                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    | Parents                         | Comment                                                                                                                                                                                    |
| ------------------- | ------------------------ | ------- | -------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| avatar_url          | varchar(2048)            |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | Profile image URL from Clerk; null when the user has none.                                                                                                                                 |
| bio                 | varchar(160)             |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | Short text the user wrote about themselves. Lives only in choco-api, not in Clerk; null when the user has none.                                                                            |
| created_at          | timestamp with time zone |         | false    |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | When the row was created.                                                                                                                                                                  |
| deleted_at          | timestamp with time zone |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | When the row was soft-deleted; null while it is not.                                                                                                                                       |
| display_name        | varchar(256)             |         | false    |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | Name shown to other users. Defaults to the username when Clerk has no name.                                                                                                                |
| id                  | uuid                     |         | false    | [public.comment_reactions](public.comment_reactions.md) [public.comments](public.comments.md) [public.conversations](public.conversations.md) [public.feedback_entries](public.feedback_entries.md) [public.media](public.media.md) [public.messages](public.messages.md) [public.notifications](public.notifications.md) [public.post_likes](public.post_likes.md) [public.posts](public.posts.md) [public.reports](public.reports.md) [public.user_blocks](public.user_blocks.md) [public.user_follows](public.user_follows.md) [public.user_roles](public.user_roles.md) [public.users](public.users.md) |                                 | Primary key, generated by the API.                                                                                                                                                         |
| identity_id         | varchar(64)              |         | false    |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | Clerk user id (the sub claim) that links the row to its Clerk account.                                                                                                                     |
| identity_updated_at | timestamp with time zone |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | When Clerk last changed the account, taken from the event or the Clerk response that last wrote the profile; an event with an earlier or equal time is ignored. Null until the first sync. |
| is_deleted          | boolean                  |         | false    |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | True when the row is soft-deleted. Queries skip such rows unless they ask for them.                                                                                                        |
| modified_at         | timestamp with time zone |         | false    |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | When the row was last changed.                                                                                                                                                             |
| suspended_at        | timestamp with time zone |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | When an administrator suspended the user; null when the user is not suspended. A suspended user can read but cannot create or change anything.                                             |
| suspended_by        | uuid                     |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             | [public.users](public.users.md) | Administrator who suspended the user; null when the user is not suspended.                                                                                                                 |
| suspension_reason   | varchar(150)             |         | true     |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | Why the user was suspended, shown to the user; null when the user is not suspended.                                                                                                        |
| username            | varchar(64)              |         | false    |                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |                                 | Handle copied from Clerk. Unique among users that are not deleted.                                                                                                                         |

## Constraints

| Name                        | Type        | Definition                                                         |
| --------------------------- | ----------- | ------------------------------------------------------------------ |
| fk_users_users_suspended_by | FOREIGN KEY | FOREIGN KEY (suspended_by) REFERENCES users(id) ON DELETE RESTRICT |
| pk_users                    | PRIMARY KEY | PRIMARY KEY (id)                                                   |
| users_created_at_not_null   | n           | NOT NULL created_at                                                |
| users_display_name_not_null | n           | NOT NULL display_name                                              |
| users_id_not_null           | n           | NOT NULL id                                                        |
| users_identity_id_not_null  | n           | NOT NULL identity_id                                               |
| users_is_deleted_not_null   | n           | NOT NULL is_deleted                                                |
| users_modified_at_not_null  | n           | NOT NULL modified_at                                               |
| users_username_not_null     | n           | NOT NULL username                                                  |

## Indexes

| Name                  | Definition                                                                                              |
| --------------------- | ------------------------------------------------------------------------------------------------------- |
| ix_users_identity_id  | CREATE UNIQUE INDEX ix_users_identity_id ON public.users USING btree (identity_id)                      |
| ix_users_suspended_by | CREATE INDEX ix_users_suspended_by ON public.users USING btree (suspended_by)                           |
| ix_users_username     | CREATE UNIQUE INDEX ix_users_username ON public.users USING btree (username) WHERE (is_deleted = false) |
| pk_users              | CREATE UNIQUE INDEX pk_users ON public.users USING btree (id)                                           |

## Relations

```mermaid
erDiagram

"public.comment_reactions" }o--|| "public.users" : "FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.comments" }o--|| "public.users" : "FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.conversations" }o--|| "public.users" : "FOREIGN KEY (first_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.conversations" }o--|| "public.users" : "FOREIGN KEY (second_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.feedback_entries" }o--|| "public.users" : "FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.media" }o--|| "public.users" : "FOREIGN KEY (owner_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.messages" }o--|| "public.users" : "FOREIGN KEY (sender_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.notifications" }o--|| "public.users" : "FOREIGN KEY (actor_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.notifications" }o--|| "public.users" : "FOREIGN KEY (recipient_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.post_likes" }o--|| "public.users" : "FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.posts" }o--|| "public.users" : "FOREIGN KEY (author_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--|| "public.users" : "FOREIGN KEY (reporter_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--o| "public.users" : "FOREIGN KEY (resolved_by_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.reports" }o--o| "public.users" : "FOREIGN KEY (target_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_blocks" }o--|| "public.users" : "FOREIGN KEY (blocked_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_blocks" }o--|| "public.users" : "FOREIGN KEY (blocker_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_follows" }o--|| "public.users" : "FOREIGN KEY (followed_user_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_follows" }o--|| "public.users" : "FOREIGN KEY (follower_id) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_roles" }o--o| "public.users" : "FOREIGN KEY (assigned_by) REFERENCES users(id) ON DELETE RESTRICT"
"public.user_roles" }o--|| "public.users" : "FOREIGN KEY (user_id) REFERENCES users(id) ON DELETE CASCADE"
"public.users" }o--o| "public.users" : "FOREIGN KEY (suspended_by) REFERENCES users(id) ON DELETE RESTRICT"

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
```

---

> Generated by [tbls](https://github.com/k1LoW/tbls)
