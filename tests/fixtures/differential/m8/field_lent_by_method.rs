#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<std::boxed::Box<Node>>, Items: Option<Vec<i32>> }
struct Box { _item: Option<std::boxed::Box<Node>> }
impl Box { fn Get(&self) -> Option<&Node> { self._item.as_deref() } }
fn main() {}
