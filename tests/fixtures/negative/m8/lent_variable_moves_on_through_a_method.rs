struct Node { value: i32, next: Option<Box<Node>> }
impl Node {
    fn following(&mut self) -> Option<&mut Node> { self.next.as_deref_mut() }
}
struct Chain { head: Option<Box<Node>> }
impl Chain {
    fn first(&mut self) -> Option<&mut Node> { self.head.as_deref_mut() }
}
fn main() {
    let mut c = Chain { head: Some(Box::new(Node { value: 1, next: Some(Box::new(Node { value: 2, next: Some(Box::new(Node { value: 3, next: None })) })) })) };
    let mut n = c.first();
    while let Some(x) = n {
        x.value *= 10;
        n = x.following();
    }
    let mut m = c.first();
    while let Some(x) = m {
        x.value += 1;
        m = x.following();
    }
    let h = c.head.as_ref().unwrap();
    std::process::exit(h.value + h.next.as_ref().unwrap().value + h.next.as_ref().unwrap().next.as_ref().unwrap().value);
}
