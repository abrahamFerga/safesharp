#![allow(dead_code)]
struct Node { value: i32, next: Option<Box<Node>> }
struct Chain { head: Option<Box<Node>> }
impl Chain {
    fn push(&mut self, value: i32) { let next = self.head.take(); self.head = Some(Box::new(Node { value, next })); }
    fn first(&self) -> &Option<Box<Node>> { &self.head }
    fn first_mut(&mut self) -> &mut Option<Box<Node>> { &mut self.head }
    fn second(&self) -> &Option<Box<Node>> {
        let x = self.first();
        let n = &x.as_ref().unwrap().next;
        n
    }
    fn second_mut(&mut self) -> &mut Option<Box<Node>> {
        let x = self.first_mut();
        let n = &mut x.as_mut().unwrap().next;
        n
    }
}
fn main() {
    let mut c = Chain { head: None };
    c.push(3); c.push(2); c.push(1);
    c.second_mut().as_mut().unwrap().value = 7;
    std::process::exit(c.head.as_ref().unwrap().next.as_ref().unwrap().value);
}
