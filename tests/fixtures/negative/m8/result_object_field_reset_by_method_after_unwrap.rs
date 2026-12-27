struct Node { value: i32 }
struct Holder { content: Result<Node, i32> }
impl Holder {
    fn reset(&mut self, value: i32) { self.content = Err(value); }
}

fn main() {
    let mut holder = Holder { content: Ok(Node { value: 3 }) };
    let node = holder.content.unwrap();
    holder.reset(4);
    std::process::exit(node.value);
}
