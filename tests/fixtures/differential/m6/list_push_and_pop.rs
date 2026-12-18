struct Node { value: i32, next: Option<Box<Node>> }
struct Stack { head: Option<Box<Node>> }

impl Stack {
    fn push(&mut self, value: i32) {
        let mut node = Box::new(Node { value, next: None });
        node.next = self.head.take();
        self.head = Some(node);
    }

    fn try_pop(&mut self, value: &mut i32) -> bool {
        let Some(node) = self.head.take() else { return false };
        self.head = node.next;
        *value = node.value;
        true
    }
}

fn main() {
    let mut stack = Stack { head: None };
    for i in 1..=4 { stack.push(i * i); }
    let mut value = 0;
    while stack.try_pop(&mut value) { println!("{value}"); }
}
