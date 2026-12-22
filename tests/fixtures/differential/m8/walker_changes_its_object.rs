struct Counter { x: i32 }
impl Counter { fn bump(&mut self) { self.x += 1; } }
struct Node { s: Counter, value: i32, next: Option<Box<Node>> }
struct Chain { head: Option<Box<Node>> }
impl Chain {
    fn get(&mut self, mut i: i32) -> Option<&mut Node> {
        let mut n = &mut self.head;
        while i > 0 {
            match n {
                Some(node) => {
                    node.s.bump();
                    let v = &mut node.value;
                    *v += 100;
                    n = &mut node.next;
                }
                None => break,
            }
            i -= 1;
        }
        n.as_deref_mut()
    }
}
fn main() {
    let mut c = Chain { head: Some(Box::new(Node { s: Counter { x: 0 }, value: 2, next: Some(Box::new(Node { s: Counter { x: 0 }, value: 1, next: None })) })) };
    let v = c.get(1).unwrap().value;
    std::process::exit(v * 10 + c.head.as_ref().unwrap().s.x);
}
