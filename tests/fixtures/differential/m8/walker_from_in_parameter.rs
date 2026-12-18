struct Node { value: i32, next: Option<Box<Node>> }
struct Chain { head: Option<Box<Node>> }
struct Cursor { count: i32 }
impl Cursor {
    fn at<'a>(&mut self, c: &'a Chain, mut i: i32) -> Option<&'a Node> {
        self.count += 1;
        let mut n = &c.head;
        while let Some(x) = n {
            if i == 0 { break; }
            n = &x.next;
            i -= 1;
        }
        n.as_deref()
    }
}
fn main() {
    let c = Chain { head: Some(Box::new(Node { value: 1, next: Some(Box::new(Node { value: 2, next: None })) })) };
    let mut k = Cursor { count: 0 };
    let a = k.at(&c, 1).unwrap().value;
    std::process::exit(a * 10 + k.count);
}
